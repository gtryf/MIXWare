using System;
using System.Collections.Generic;
using System.Linq;

namespace MIXLib
{
    public enum Sign
    {
        Positive,
        Negative
    }

    /*
     * Structure of a MIX Word:
     * +-----------------------+
     * | 0 | 1 | 2 | 3 | 4 | 5 |
     * +-----------------------+
     * | - | D | D | D | D | D |
     * +-----------------------+
     * 
     * Locations 1-5 are one byte (6 bits) each and contain numerical data.
     * Location 0 is a single bit and contains the sign of the word.
     * 
     * We choose (by convention) that 1 stands for negative while 0 stands for positive.
     */
    public class MIXWord
    {
        #region Constants

        private const int WORD_SIZE = 5;
        private const int BYTE_SIZE = 6;

        #endregion

        #region Masks

        // The five bytes take the low 30 bits; the sign is bit 30.
        private const int ALL_ONE = (1 << (WORD_SIZE * BYTE_SIZE)) - 1;
        private const int SIGN_POS = 1 << (WORD_SIZE * BYTE_SIZE);
        private const int MINUS_MASK = SIGN_POS;
        private const int PLUS_MASK = ALL_ONE;

        // Every bit a word can hold: the sign and the five bytes.
        private const int WORD_BITS = SIGN_POS | ALL_ONE;

        // The bits of bytes l to r (1 <= l <= r <= 5).
        private static int FieldMask(int l, int r) =>
            ((1 << (BYTE_SIZE * (r - l + 1))) - 1) << (BYTE_SIZE * (WORD_SIZE - r));

        public static int MaxValue => ALL_ONE;

        #endregion

        #region Data handling

        private int data;

        #region Sign
        public Sign Sign
        {
            get
            {
                if ((data & SIGN_POS) == SIGN_POS)
                    return Sign.Negative;
                else
                    return Sign.Positive;
            }
            set
            {
                if (value == Sign.Positive)
                    data &= PLUS_MASK;
                else
                    data |= MINUS_MASK;
            }
        }
        #endregion

        #region Managing the whole of the value
        public int UnsignedValue
        {
			get => data & ALL_ONE;
            set
            {
                if (value > ALL_ONE)
                    throw new Exception("Value too large to fit in word.");

                data &= SIGN_POS;
                data |= value;
            }
        }

        public int Value
        {
			get => (data & SIGN_POS) == SIGN_POS ? -UnsignedValue : UnsignedValue;
            set
            {
                this.UnsignedValue = Math.Abs(value);

                Sign = Sign.Positive;
                if (value < 0)
                    Sign = Sign.Negative;
            }
        }
        #endregion

        #region Fields

        public int this[byte index]
        {
            get
            {
                if (index < 0 || index > WORD_SIZE)
                    throw new Exception("Invalid word index.");

                if (index == 0)
                    return Sign == Sign.Positive ? 0 : 1;

                return (data & FieldMask(index, index)) >> ((WORD_SIZE - index) * BYTE_SIZE);
            }
            set
            {
                if (index < 0 || index > WORD_SIZE)
                    throw new Exception("Invalid word index.");

                if (index == 0)
                {
                    if (value == 1)
                        Sign = Sign.Negative;
                    else if (value == 0)
                        Sign = Sign.Positive;
                    else
                        throw new Exception("Invalid sign value.");
                }
                else
                {
                    SetBits(index, index, value);
                }
            }
        }

        public int this[byte l, byte r]
        {
            get
            {
                // If the fieldspecs are given in the wrong order
                if (l > r)
                {
                    byte t = r;
                    r = l;
                    l = t;
                }

                if (l < 0 || l > WORD_SIZE)
                    throw new Exception("Invalid word index (left).");

                if (r < 0 || r > WORD_SIZE)
                    throw new Exception("Invalid word index (right).");

                if (r == 0)
                    return this[0];

                bool useSign = false;
                if (l == 0)
                {
                    l++;
                    useSign = true;
                }

                int result = (data & FieldMask(l, r)) >> ((WORD_SIZE - r) * BYTE_SIZE);

                if (useSign && Sign == Sign.Negative)
                    return -result;

                return result;
            }
            set
            {
                // If the fieldspecs are given in the wrong order
                if (l > r)
                {
                    byte t = r;
                    r = l;
                    l = t;
                }

                if (l < 0 || l > WORD_SIZE)
                    throw new Exception("Invalid word index (left).");

                if (r < 0 || r > WORD_SIZE)
                    throw new Exception("Invalid word index (right).");

                if (r == 0)
                {
                    this[0] = value;
                    return;
                }

                bool useSign = false;
                if (l == 0)
                {
                    l++;
                    useSign = true;
                }

                SetBits(l, r, value);

                if (useSign)
                {
                    // Clear sign
                    data &= PLUS_MASK;
                    Sign = value < 0 ? Sign.Negative : Sign.Positive;
                }
            }
        }

        // Puts the magnitude of value into bytes l to r (1 <= l <= r <= 5), leaving the sign
        // and the other bytes alone. A magnitude that does not fit the field is refused.
        private void SetBits(int l, int r, int value)
        {
            int magnitude = Math.Abs(value);
            if (magnitude >> (BYTE_SIZE * (r - l + 1)) != 0)
                throw new ArgumentOutOfRangeException(nameof(value), string.Format("{0} does not fit in bytes {1} to {2}.", value, l, r));

            data &= WORD_BITS & ~FieldMask(l, r);
            data |= magnitude << (BYTE_SIZE * (WORD_SIZE - r));
        }

        #endregion

        #endregion

        #region Constructors

        public MIXWord() { Value = 0; }
        public MIXWord(byte v)
        {
            Value = v;
        }

        public MIXWord(int v)
        {
            Value = v;
        }

        public MIXWord(MIXWord w)
        {
            data = w.data;
        }

        public MIXWord(Sign sign, int magnitude)
        {
            UnsignedValue = magnitude;
            Sign = sign;
        }

        #endregion

        #region Sign-preserving access

        public void CopyFrom(MIXWord w) => data = w.data;

        // Reads a signed decimal number; "-0" gives minus zero.
        public static bool TryParse(string text, out MIXWord word)
        {
            word = null;
            if (string.IsNullOrEmpty(text))
                return false;

            var sign = Sign.Positive;
            if (text[0] == '-' || text[0] == '+')
            {
                sign = text[0] == '-' ? Sign.Negative : Sign.Positive;
                text = text.Substring(1);
            }

            if (text.Length == 0 || !text.All(char.IsDigit) || !long.TryParse(text, out long magnitude) || magnitude > MaxValue)
                return false;

            word = new MIXWord(sign, (int)magnitude);
            return true;
        }

        // The field (L:R), with f = 8L + R, shifted to the right. The sign is
        // taken only if the field includes it; otherwise it is +.
        public MIXWord Field(int f)
        {
            byte l = (byte)(f / 8), r = (byte)(f % 8);
            Sign sign = l == 0 ? Sign : Sign.Positive;
            if (l == 0) l = 1;

            return new MIXWord(sign, r == 0 ? 0 : this[l, r]);
        }

        // Stores the rightmost bytes of source into the field f, as STA does.
        public void StoreField(MIXWord source, int f)
        {
            byte l = (byte)(f / 8), r = (byte)(f % 8);
            if (l == 0)
            {
                Sign = source.Sign;
                l = 1;
            }

            if (r >= l)
                this[l, r] = source[(byte)(5 - (r - l)), 5];
        }

        // Sets the result of an addition; a zero result keeps the current sign.
        public void SetSum(int sum)
        {
            if (sum == 0)
                UnsignedValue = 0;
            else
                Value = sum;
        }

        #endregion

        #region Operators

        #region Conversions

		public static implicit operator int(MIXWord w) => w.Value;

		public static explicit operator byte(MIXWord w) => (byte)w.Value;

		public static implicit operator MIXWord(byte b) => new MIXWord(b);

		public static explicit operator MIXWord(int i) => new MIXWord(i);

        #endregion

        #region Unary Operators

		public static MIXWord operator +(MIXWord w) => new MIXWord(w);

		public static MIXWord operator -(MIXWord w)
		    => new MIXWord(w.Sign == Sign.Positive ? Sign.Negative : Sign.Positive, w.UnsignedValue);

		public static MIXWord operator ++(MIXWord w) => new MIXWord(w + 1);

		public static MIXWord operator --(MIXWord w) => new MIXWord(w - 1);

        #endregion

        #region Binary Operators

        public static MIXWord operator +(MIXWord w1, MIXWord w2)
        {
            var result = new MIXWord(w1);
            result.SetSum(w1.Value + w2.Value);
            return result;
        }

        public static MIXWord operator -(MIXWord w1, MIXWord w2)
        {
            var result = new MIXWord(w1);
            result.SetSum(w1.Value - w2.Value);
            return result;
        }

        #endregion

        #region Comparison Operatod

        public static bool operator ==(MIXWord w1, MIXWord w2)
        {
            if ((object)w1 == null)
                return ((object)w2 == null);
            else if ((object)w2 == null)
                return ((object)w1 == null);
            else
                return w1.Equals(w2);
        }

        public static bool operator !=(MIXWord w1, MIXWord w2)
        {
            if ((object)w1 == null)
                return ((object)w2 != null);
            else if ((object)w2 == null)
                return ((object)w1 != null);
            else
                return !w1.Equals(w2);
        }

        public static bool operator <(MIXWord w1, MIXWord w2)
		    => w1.Value < w2.Value;

        public static bool operator >(MIXWord w1, MIXWord w2)
		    => w1.Value > w2.Value;

        public static bool operator <=(MIXWord w1, MIXWord w2)
		    => w1.Value <= w2.Value;

        public static bool operator >=(MIXWord w1, MIXWord w2)
		    => w1.Value >= w2.Value;

        #endregion

        #endregion

        #region Overrides

        public override bool Equals(object obj)
        {
            if (!(obj is MIXWord))
                throw new ApplicationException("Equals: parameter is not a MIXWord.");
            MIXWord other = obj as MIXWord;
            return this.Value == other.Value;
        }

		public override int GetHashCode() => Value.GetHashCode();

        public override string ToString()
        {
            return "[" + (Sign == Sign.Positive ? "+|" : "-|") +
                string.Format("{0:D2}", this[1]) + "|" +
                string.Format("{0:D2}", this[2]) + "|" +
                string.Format("{0:D2}", this[3]) + "|" +
                string.Format("{0:D2}", this[4]) + "|" +
                string.Format("{0:D2}", this[5]) + "|" + 
                "]";
        }

        #endregion

        #region Helpers for Construction

        public static MIXWord FromByteArray(byte[] buffer)
        {
            MIXWord result = new MIXWord();

            for (byte i = 0; i < 6; i++)
                result[i] = buffer[i];

            return result;
        }

        public byte[] ToByteArray()
        {
            byte[] result = new byte[6];

            for (byte i = 0; i < 6; i++)
                result[i] = (byte)this[i];

            return result;
        }

        #endregion

        public string ToInstructionString()
        {
            return "[" + (Sign == Sign.Positive ? "+|" : "-|") +
                string.Format("{0:D4}", this[1, 2]) + "|" +
                string.Format("{0:D2}", this[3]) + "|" +
                string.Format("{0:D2}", this[4]) + "|" +
                string.Format("{0:D2}", this[5]) + "|" +
                "]";
        }
    }
}