using System;
using System.IO;
using System.Linq;
using System.Text;

namespace MIXLib
{
    #region Abstract Device

    public abstract class MIXDevice
    {
        /// <summary>
        /// The descriptive name of this device
        /// </summary>
        public string Name { get; private set; }
        /// <summary>
        /// The device's backing store
        /// </summary>
        protected Stream Store 
        {
			get => store;
            set 
            {
                lock (this)
                {
                    Ready = false;
                    store = value;
                    StoreChanged();
                    Ready = true;
                }
            }
        }

        public bool Ready { get; protected set; }

        private Stream store;

        protected virtual void StoreChanged() { }

        /// <summary>
        /// The device's block size in MIX words
        /// </summary>
        public byte BlockSize { get; private set; }
        /// <summary>
        /// The MIX machine this device is attached to
        /// </summary>
        protected MIXMachine Machine { get; private set; }
        
        protected MIXDevice(MIXMachine machine, string name, Stream store, byte blockSize)
        {
            Name = name;
            Store = store;
            BlockSize = blockSize;
            Machine = machine;
        }

        public void Redirect(Stream newStore)
        {
            if (Store != null) Store.Close();
            Store = newStore;
        }

        public void Flush()
        {
            if (Store != null && Store.CanWrite) Store.Flush();
        }

        protected string MIXWordToString(MIXWord w)
        {
            string result = "";

            for (byte i = 1; i < 6; i++)
            {
                var ch = from c in MIXMachine.CHAR_TABLE
                         where w[i] == c.Value
                         select c.Key;
                result += ch.DefaultIfEmpty('█').First().ToString();
            }

            return result;
        }

        // Stores one line of input as a block: cut or padded to the block size,
        // with a blank in place of any character that MIX does not have.
        protected void ReadCharacters(string line, int M)
        {
            line = line.PadRight(BlockSize * 5);

            for (int j = 0; j < BlockSize; j++)
            {
                MIXWord w = new MIXWord();
                for (byte i = 1; i < 6; i++)
                {
                    char c = line[j * 5 + i - 1];
                    if (MIXMachine.CHAR_TABLE.TryGetValue(char.ToUpperInvariant(c), out var code))
                        w[i] = code;
                    else
                        Machine.Report(string.Format("{0}: '{1}' is not a MIX character, read as a blank.", Name, c));
                }

                Machine.Memory[M + j] = w;
            }
        }

        public override string ToString()
        {
            string result = "";
            if (Store == null)
                result = string.Format("NAME: {0}; BLOCK SIZE: {1}; BACKING STORE: N/A", Name, BlockSize);
            else if (Store is FileStream)
                result = string.Format("NAME: {0}, BLOCK SIZE: {1}, BACKING STORE: {2}", Name, BlockSize, (Store as FileStream).Name);
            else if (Store is MemoryStream)
                result = string.Format("NAME: {0}, BLOCK SIZE: {1}, BACKING STORE: MEMORY", Name, BlockSize);
            else
                result = string.Format("NAME: {0}, BLOCK SIZE: {1}, BACKING STORE: CONSOLE", Name, BlockSize);

            return string.Format(result);
        }

        public void Out(int M) => OutProc(M);

        public void In(int M) => InProc(M);

        public void IOC(int M) => IOCProc(M);

        protected abstract void OutProc(object M);
        protected abstract void InProc(object M);
        protected abstract void IOCProc(object M);
    }

    #endregion

    #region Tapes and Disks

    /// <summary>
    /// A device that transfers whole words in blocks. The backing store holds six bytes
    /// per word: the sign, followed by the five bytes of the word.
    /// </summary>
    public abstract class BlockDevice : MIXDevice
    {
        private const int WORD_BYTES = 6;

        protected BlockDevice(MIXMachine machine, string name, Stream store) : base(machine, name, store, 100) { }

        protected long BlockBytes => BlockSize * WORD_BYTES;

        protected void WriteBlock(int M)
        {
            for (int i = 0; i < BlockSize; i++)
            {
                byte[] buffer = Machine.Memory[M + i].ToByteArray();
                Store.Write(buffer, 0, buffer.Length);
            }
            Store.Flush();
        }

        // Anything that was never written reads as +0.
        protected void ReadBlock(int M)
        {
            byte[] block = new byte[BlockBytes];
            long start = Store.CanSeek ? Store.Position : 0;
            Store.ReadAtLeast(block, block.Length, false);

            // A short read still moves the store on by a whole block.
            if (Store.CanSeek)
                Store.Position = start + BlockBytes;

            // The block holds a sign byte of 0 or 1 and five bytes below 64 for each word.
            var words = new MIXWord[BlockSize];
            byte[] buffer = new byte[WORD_BYTES];
            for (int i = 0; i < BlockSize; i++)
            {
                Array.Copy(block, i * WORD_BYTES, buffer, 0, WORD_BYTES);
                if (buffer[0] > 1 || buffer.Skip(1).Any(b => b > 63))
                {
                    // Nothing is read: the store goes back to the block and the IN stays to be executed.
                    if (Store.CanSeek)
                        Store.Position = start;
                    Machine.StopAtCurrentInstruction(StopReason.Fault, string.Format("{0}: the block holds bytes that are not a MIX word.", Name));
                    return;
                }
                words[i] = MIXWord.FromByteArray(buffer);
            }

            for (int i = 0; i < BlockSize; i++)
                Machine.Memory[M + i].CopyFrom(words[i]);
        }
    }

    public class Tape : BlockDevice
    {
        public Tape(MIXMachine machine, Stream store) : base(machine, "TAPE", store) { }

        protected override void OutProc(object data)
        {
            lock (this)
            {
                Ready = false;

                if (Store != null)
                    WriteBlock((int)data);

                Ready = true;
            }
        }

        protected override void InProc(object data)
        {
            lock (this)
            {
                Ready = false;

                if (Store != null)
                    ReadBlock((int)data);

                Ready = true;
            }
        }

        protected override void IOCProc(object data)
        {
            lock (this)
            {
                Ready = false;

                if (Store != null)
                {
                    int M = (int)data;
                    if (M == 0)
                        Store.Position = 0;
                    else
                        Store.Position = Math.Max(0, Store.Position + M * BlockBytes);
                }

                Ready = true;
            }
        }
    }

    public class Disk : BlockDevice
    {
        /// <summary>
        /// Number of blocks on a disk unit
        /// </summary>
        public const int Capacity = 4096;

        public Disk(MIXMachine machine, Stream store) : base(machine, "DISK", store) { }

        // The block to work on is given by rX. A block that is not on the disk stops the machine
        // at the I/O word before anything moves: the caller then reads, writes and seeks nothing.
        private bool Position()
        {
            if (Store == null)
                return false;

            int block = Machine.X.Value;
            if (block < 0 || block >= Capacity)
            {
                Machine.StopAtCurrentInstruction(StopReason.Fault, string.Format("{0}: there is no block {1}.", Name, block));
                return false;
            }

            Store.Position = block * BlockBytes;
            return true;
        }

        protected override void OutProc(object data)
        {
            lock (this)
            {
                Ready = false;

                if (Position())
                    WriteBlock((int)data);

                Ready = true;
            }
        }

        protected override void InProc(object data)
        {
            lock (this)
            {
                Ready = false;

                if (Position())
                    ReadBlock((int)data);

                Ready = true;
            }
        }

        protected override void IOCProc(object data)
        {
            lock (this)
            {
                Ready = false;

                if ((int)data == 0)
                    Position();

                Ready = true;
            }
        }
    }

    #endregion

    #region Card Reader

    public class CardReader : MIXDevice
    {
        public CardReader(MIXMachine machine, Stream store) : base(machine, "CARD_READER", store, 16) { }

        protected override void OutProc(object data)
        {
        }

        protected StreamReader storeReader;
        protected override void StoreChanged()
        {
            if (storeReader != null) storeReader.Close();
            if (Store != null)
                storeReader = new StreamReader(Store, true);
            else
                storeReader = null;
        }

        protected override void InProc(object data)
        {
            lock (this)
            {
                Ready = false;

                // With no card left, nothing is read and the machine stops at the IN.
                if (Store != null && storeReader.Peek() != -1)
                    ReadCharacters(storeReader.ReadLine(), (int)data);
                else
                    Machine.StopAtCurrentInstruction(StopReason.Fault, "CARD_READER: no more cards");

                Ready = true;
            }
        }

        protected override void IOCProc(object data)
        {
        }
    }

    #endregion

    #region Card Punch

    public class CardPunch : MIXDevice
    {
        public CardPunch(MIXMachine machine, Stream store) : base(machine, "CARD_PUNCH", store, 16) { }

        protected override void OutProc(object data)
        {
            lock (this)
            {
                Ready = false;

                if (Store != null)
                {
                    int M = (int)data;
                    if (Store.CanSeek)
                        Store.Seek(0, SeekOrigin.End);

                    for (int j = 0; j < BlockSize; j++)
                    {
                        string outp = MIXWordToString(Machine.Memory[M + j]);
                        storeWriter.Write(outp);
                    }
                    storeWriter.WriteLine();
                }

                Ready = true;
            }
        }

        protected StreamWriter storeWriter;
        protected override void StoreChanged()
        {
            if (storeWriter != null) storeWriter.Close();
            if (Store != null)
            {
                storeWriter = new StreamWriter(Store);
                storeWriter.AutoFlush = true;
            }
            else
                storeWriter = null;
        }

        protected override void InProc(object data)
        {
        }

        protected override void IOCProc(object data)
        {
        }
    }

    #endregion

    #region Line Printer

    public class LinePrinter : MIXDevice
    {
        public LinePrinter(MIXMachine machine, Stream store) : base(machine, "LINE_PRINTER", store, 24) { }

        protected override void OutProc(object data)
        {
            lock (this)
            {
                Ready = false;

                if (Store != null)
                {
                    int M = (int)data;

                    StreamWriter writer = new StreamWriter(Store);
                    for (int j = 0; j < BlockSize; j++)
                    {
                        string outp = MIXWordToString(Machine.Memory[M + j]);
                        writer.Write(outp);
                    }
                    writer.WriteLine();
                    writer.Flush();
                }

                Ready = true;
            }
        }

        protected override void InProc(object M)
        {
        }

        protected override void IOCProc(object data)
        {
            lock (this)
            {
                Ready = false;

                if (Store != null)
                {
                    int M = (int)data;
                    if (M == 0)
                    {
                        StreamWriter writer = new StreamWriter(Store);
                        writer.Write('\f');
                        writer.Flush();
                    }
                }

                Ready = true;
            }
        }
    }

    #endregion

    #region Terminal

    public class Terminal
        : MIXDevice
    {
        public Terminal(MIXMachine machine, Stream store) : base(machine, "TERMINAL", store, 14) { }

        protected override void OutProc(object data)
        {
            lock (this)
            {
                Ready = false;

                if (Store != null)
                {
                    int M = (int)data;

                    StreamWriter writer = new StreamWriter(Store);
                    for (int j = 0; j < BlockSize; j++)
                    {
                        string outp = MIXWordToString(Machine.Memory[M + j]);
                        writer.Write(outp);
                    }
                    writer.WriteLine();
                    writer.Flush();
                }

                Ready = true;
            }
        }

        protected override void InProc(object data)
        {
            lock (this)
            {
                Ready = false;

                // With no line yet, nothing is read and the IN waits to be executed again.
                string line = Machine.NextTerminalLine();
                if (line != null)
                    ReadCharacters(line, (int)data);
                else
                    Machine.StopAtCurrentInstruction(StopReason.WaitingForInput, "TERMINAL: waiting for input");

                Ready = true;
            }
        }

        protected override void IOCProc(object data)
        {
        }
    }

    #endregion

    #region Paper Tape

    public class PaperTape
        : MIXDevice
    {
        public PaperTape(MIXMachine machine, Stream store) : base(machine, "PAPER_TAPE", store, 14) { }

        // Where the next input line starts. Output always goes to the end of the tape.
        private long readPosition;

        protected override void StoreChanged() => readPosition = 0;

        protected override void OutProc(object data)
        {
            lock (this)
            {
                Ready = false;

                if (Store != null)
                {
                    int M = (int)data;

                    if (Store.CanSeek)
                        Store.Seek(0, SeekOrigin.End);

                    StreamWriter writer = new StreamWriter(Store);
                    for (int j = 0; j < BlockSize; j++)
                    {
                        string outp = MIXWordToString(Machine.Memory[M + j]);
                        writer.Write(outp);
                    }
                    writer.WriteLine();
                    writer.Flush();
                }

                Ready = true;
            }
        }

        protected override void InProc(object data)
        {
            lock (this)
            {
                Ready = false;

                if (Store != null && Store.CanRead)
                {
                    string line = ReadLine();
                    if (line != null)
                        ReadCharacters(line, (int)data);
                }

                Ready = true;
            }
        }

        // Reads byte by byte, so that nothing is buffered past the end of the line.
        private string ReadLine()
        {
            if (Store.CanSeek)
                Store.Position = readPosition;

            var bytes = new MemoryStream();
            int b = Store.ReadByte();
            if (b == -1)
                return null;

            while (b != -1 && b != '\n')
            {
                bytes.WriteByte((byte)b);
                b = Store.ReadByte();
            }

            if (Store.CanSeek)
                readPosition = Store.Position;

            return Encoding.UTF8.GetString(bytes.ToArray()).TrimStart('\uFEFF').TrimEnd('\r');
        }

        protected override void IOCProc(object data)
        {
            lock (this)
            {
                Ready = false;

                if ((int)data == 0)
                    readPosition = 0;

                Ready = true;
            }
        }
    }

    #endregion
}