using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;

namespace MIXLib.Parser
{
    /* The MIXAL Grammar:
     * 
     * A program is a sequence of statements followed by an END statement:
     * 
     * <prog>        --> <statement>+ PSEUDO["END"] <w_value>
     * 
     * A statement is either a label or an instruction
     * 
     * <statement>   --> LABEL | <instruction>
     * 
     * An instruction is a keyword or a pseudo operation followed by an operand
     * 
     * <instruction> --> PSEUDO <w_value> |
     *                   KEYWORD <a_part> <i_part> <f_part>
     *                   
     * <a_part>  --> epsilon | <expression> | <literal>
     * <i_part>  --> epsilon | COMA <expression>
     * <f_part>  --> epsilon | LPAREN <expression> RPAREN
     * <w_value_part> --> <expression> <f_part>
     * <w_value> --> <w_value_part> | <w_value> COMA <w_value_part>
     * <literal> --> EQUALS <w_value> EQUALS
     * 
     * <atom> --> SYMBOL | NUMBER | STAR
     * <expression> --> <atom> |
     *                  PLUS <atom> |
     *                  MINUS <atom> |
     *                  <expression> PLUS <atom> |
     *                  <expression> MINUS <atom> |
     *                  <expression> STAR <atom> |
     *                  <expression> SLASH <atom> |
     *                  <expression> SLASHSLASH <atom> |
     *                  <expression> COLON <atom>
     */

    public struct ErrorInfo
    {
        public int Line;
        public byte Column;
        public string Text;
    }

    public class Parser
    {
        private struct FutureReference
        {
            public int Location;
            public int SourceLocation;
            public string Symbol;
            public MIXWord Index;
            public MIXWord Field;
            public MIXWord OpCode;
        }

        private Dictionary<byte, int> localSymbs;
        // The digit of a dH label on the line being parsed, if any.
        private byte? lineLocal;
        private string endLabel;

        private int locCounter;
        private int insertionPoint;
        private Dictionary<string, MIXWord> symbolTable;
        private IEnumerable<Token> tokStream;

        private IList<ErrorInfo> errors;
        private IList<ErrorInfo> warnings;
        private IList<MemoryCell> assembly;
		private IList<FutureReference> futureRefs;

        private readonly TextReader reader;

		public IEnumerable<MemoryCell> Assembly => assembly.AsEnumerable();

		public Dictionary<string, MIXWord> SymbolTable => symbolTable;

		public IEnumerable<ErrorInfo> Errors => errors.AsEnumerable();

		public IEnumerable<ErrorInfo> Warnings => warnings.AsEnumerable();

        public int LineNumber { get; set; }

        public MIXWord StartLoc { get; private set; }

        public Parser(TextReader reader)
        {
            locCounter = insertionPoint = 0;
            symbolTable = new Dictionary<string, MIXWord>();

            assembly = new List<MemoryCell>();
            errors = new List<ErrorInfo>();
            warnings = new List<ErrorInfo>();
            futureRefs = new List<FutureReference>();
            localSymbs = new Dictionary<byte, int>();
            LineNumber = 1;
            StartLoc = null;
            this.reader = reader;
        }

        private MIXWord Atom()
        {
            var tok = tokStream.First();
            tokStream = tokStream.Skip(1);

            if (tok.Type == TokenType.SYMBOL)
            {
                var symbName = tok.Text;
                if (IsLocal(symbName))
                {
                    // dB is the closest previous dH, never one on this line.
                    var n = byte.Parse(symbName[0].ToString());
                    int k = localSymbs.TryGetValue(n, out var count) ? count : 0;
                    if (lineLocal == n)
                        k--;
                    symbName = "|" + n + "-" + k + "|";
                }
                if (!symbolTable.ContainsKey(symbName))
                    errors.Add(new ErrorInfo { Text = "ATOM: Undefined symbol: " + symbName, Line = LineNumber, Column = tok.ColumnNumber });
                else
                    return symbolTable[symbName];
            }
            else if (tok.Type == TokenType.NUMBER)
            {
                int number = int.Parse(tok.Text);
                if (number > MIXWord.MaxValue)
                {
                    errors.Add(new ErrorInfo { Text = "ATOM: The number " + number + " does not fit a word", Line = LineNumber, Column = tok.ColumnNumber });
                    return 0;
                }
                return new MIXWord(number);
            }
            else if (tok.Type == TokenType.STAR)
                return new MIXWord(locCounter);
            else
                errors.Add(new ErrorInfo { Text = "ATOM: Unexpected token: " + tok.Type, Line = LineNumber, Column = tok.ColumnNumber });

            return 0;
        }

        // The binary operations of rule 5 are defined by MIX programs, so a
        // result keeps only the five low bytes, and a zero sum keeps the sign
        // of the left operand, as ADD and SUB do.
        private static MIXWord Word(bool negative, long magnitude) =>
            new MIXWord(negative ? Sign.Negative : Sign.Positive, (int)(magnitude % (1L << 30)));

        private static MIXWord Add(MIXWord a, MIXWord b)
        {
            long sum = (long)a.Value + b.Value;
            return Word(sum == 0 ? a.Sign == Sign.Negative : sum < 0, Math.Abs(sum));
        }

        private MIXWord Expression()
        {
            MIXWord result = new MIXWord();
            Set<TokenType> firstTerm = new Set<TokenType>();

            firstTerm.Add(TokenType.PLUS); firstTerm.Add(TokenType.MINUS);
            firstTerm.Add(TokenType.STAR); firstTerm.Add(TokenType.SLASH);
            firstTerm.Add(TokenType.SLASHSLASH); firstTerm.Add(TokenType.COLON);

            if (tokStream.First().Type == TokenType.PLUS)
            {
                tokStream = tokStream.Skip(1);
                result = Atom();
            }
            else if (tokStream.First().Type == TokenType.MINUS)
            {
                tokStream = tokStream.Skip(1);
                result = -Atom();
            }
            else
                result = Atom();

            while (tokStream.ToArray().Length > 0 && firstTerm.Contains(tokStream.First().Type))
            {
                var op = tokStream.First();
                tokStream = tokStream.Skip(1);

                var term = Atom();

                switch (op.Type)
                {
                    case TokenType.PLUS:
                        result = Add(result, term);
                        break;
                    case TokenType.MINUS:
                        result = Add(result, -term);
                        break;
                    case TokenType.STAR:
                        result = Word(result.Sign != term.Sign, (long)result.UnsignedValue * term.UnsignedValue);
                        break;
                    case TokenType.SLASH:
                        if (term.UnsignedValue == 0)
                            errors.Add(new ErrorInfo { Text = "EXPRESSION: Division by zero", Line = LineNumber, Column = op.ColumnNumber });
                        else
                            result = Word(result.Sign != term.Sign, result.UnsignedValue / term.UnsignedValue);
                        break;
                    case TokenType.SLASHSLASH:
                        if (term.UnsignedValue <= result.UnsignedValue)
                            errors.Add(new ErrorInfo { Text = "EXPRESSION: The quotient of // does not fit in a word", Line = LineNumber, Column = op.ColumnNumber });
                        else
                            result = Word(result.Sign != term.Sign, ((long)result.UnsignedValue << 30) / term.UnsignedValue);
                        break;
                    case TokenType.COLON:
                        result = Add(Word(result.Sign == Sign.Negative, 8L * result.UnsignedValue), term);
                        break;
                }
            }

            return result;
        }

        public MIXWord Index()
        {
            MIXWord result = new MIXWord();

            if (tokStream.ToArray().Length > 0 && tokStream.First().Type == TokenType.COMMA)
            {
                tokStream = tokStream.Skip(1);
                result = Expression();
            }

            return result;
        }

        private bool FieldIsNext() =>
            tokStream.Any() && tokStream.First().Type == TokenType.LPAREN;

        public MIXWord Field()
        {
            MIXWord result = new MIXWord(-1);

            if (tokStream.ToArray().Length > 0 && tokStream.First().Type == TokenType.LPAREN)
            {
                tokStream = tokStream.Skip(1);
                result = Expression();
                if (tokStream.First().Type != TokenType.RPAREN)
                {
                    errors.Add(new ErrorInfo
                    {
                        Column = tokStream.First().ColumnNumber,
                        Line = LineNumber,
                        Text = string.Format("FIELD: Unexpected input: '{0}', Expected: ')'", tokStream.First().Text)
                    });
                }
                tokStream = tokStream.Skip(1);
            }

            return result;
        }

        private bool IsLocal(string s)
		    => s.Length == 2 && char.IsDigit(s[0]) && s[1] == 'B';

        private string FRefSymb;
        public MIXWord Address()
        {
            MIXWord result = new MIXWord();

            if (tokStream.ToArray().Length > 0)
            {
                var first = tokStream.First();

                if (first.Type == TokenType.COMMA || first.Type == TokenType.LPAREN)
                    return result;

                if (first.Type == TokenType.SYMBOL)
                {
                    var symbName = first.Text;
                    if (symbName.Length == 2 && char.IsDigit(symbName[0]) && symbName[1] == 'F')
                    {
                        var n = byte.Parse(symbName[0].ToString());
                        if (!localSymbs.ContainsKey(n))
                            symbName = "|" + n + "-1|";
                        else
                            symbName = "|" + n + "-" + (localSymbs[n] + 1) + "|";
                    }
                    
                    if (!IsLocal(symbName) && !symbolTable.ContainsKey(symbName))
                    {
                        FRefSymb = symbName;
                        tokStream = tokStream.Skip(1);
                        if (tokStream.Any() && tokStream.First().Type != TokenType.COMMA && tokStream.First().Type != TokenType.LPAREN)
                            errors.Add(new ErrorInfo
                            {
                                Column = tokStream.First().ColumnNumber,
                                Line = LineNumber,
                                Text = "ADDRESS: A future reference must be the whole address: " + first.Text
                            });
                        return null;
                    }
                    else
                        result = Expression();
                }
                else if (first.Type == TokenType.EQUALS)
                {
                    tokStream = tokStream.Skip(1);
                    MIXWord litVal = WordValue();
                    if (tokStream.Any() && tokStream.First().Type == TokenType.EQUALS)
                        tokStream = tokStream.Skip(1);
                    else
                        errors.Add(new ErrorInfo
                        {
                            Column = first.ColumnNumber,
                            Line = LineNumber,
                            Text = "ADDRESS: Literal constant not closed, expected: '='"
                        });

                    FRefSymb = "=" + (litVal.Sign == Sign.Negative ? "-" : "") + litVal.UnsignedValue + "=";
                    return null;
                }
                else
                    result = Expression();
            }

            return result;
        }

        public MIXWord WordValue()
        {
            MIXWord result = 0;
            MIXWord e = Expression();
            int f = WValueField();

            result.StoreField(e, f);

            while (tokStream.ToArray().Length > 0 && tokStream.First().Type == TokenType.COMMA)
            {
                tokStream = tokStream.Skip(1);
                e = Expression();
                f = WValueField();

                result.StoreField(e, f);
            }

            return result;
        }

        // The field of a W-value is (L:R) with 0 <= L <= R <= 5; without one it is (0:5).
        private int WValueField()
        {
            bool supplied = FieldIsNext();
            int f = (int)Field();
            if (!supplied)
                return 5;

            if (f < 0 || f / 8 > f % 8 || f % 8 > 5)
            {
                errors.Add(new ErrorInfo
                {
                    Line = LineNumber,
                    Column = 0,
                    Text = "LINE: Invalid field (" + f / 8 + ":" + f % 8 + ")."
                });
                return 5;
            }
            return f;
        }

        private void ParseLine(Scanner s)
        {
            tokStream = s.Tokens;
            var lblText = string.Empty;
            lineLocal = null;

            if (tokStream.First().Type == TokenType.LABEL)
            {
                lblText = tokStream.First().Text;
                if (lblText.Length == 2 && char.IsDigit(lblText[0]) && lblText[1] == 'H')
                // This is a local symbol
                {
                    var n = byte.Parse(lblText[0].ToString());
                    if (localSymbs.ContainsKey(n))
                        localSymbs[n] = localSymbs[n] + 1;
                    else
                        localSymbs.Add(n, 1);
                    lblText = "|" + n + "-" + localSymbs[n] + "|";
                    lineLocal = n;
                }
                if (tokStream.Skip(1).ToArray().Length > 0)
                {
                    if (symbolTable.ContainsKey(lblText))
                    {
                        errors.Add(new ErrorInfo
                        {
                            Column = tokStream.First().ColumnNumber,
                            Line = LineNumber,
                            Text = "LINE: Symbol already defined: " + lblText
                        });
                        lblText = string.Empty;
                    }
                    else
                        symbolTable.Add(lblText, new MIXWord(locCounter));
                    tokStream = tokStream.Skip(1);
                }
                else
                    errors.Add(new ErrorInfo
                    {
                        Column = tokStream.First().ColumnNumber,
                        Line = LineNumber,
                        Text = "LINE: Unexpected end of line, expected: KEYWORD or PSEUDO"
                    });
            }

            // Parse the rest of the sentence
            switch (tokStream.First().Type)
            {
                case TokenType.KEYWORD:
                    var instrList = from i in MIXMachine.INSTRUCTION_LIST
                                    where i.Name == tokStream.First().Text
                                    select i;
                    InstructionInfo instr = instrList.First();
                    tokStream = tokStream.Skip(1);
                    MIXWord a = Address(); MIXWord index = Index(); bool fieldSupplied = FieldIsNext(); MIXWord f = Field(); if (!fieldSupplied) f = instr.DefaultField;
                    string unfit =
                        a != null && a.UnsignedValue > 4095 ? "The address " + a.Value + " does not fit two bytes" :
                        index.Value < 0 || index.Value > 63 ? "The index " + index.Value + " does not fit a byte" :
                        f.Value < 0 || f.Value > 63 ? "The field " + f.Value + " does not fit a byte" : null;
                    if (unfit != null)
                    {
                        errors.Add(new ErrorInfo { Column = 0, Line = LineNumber, Text = "LINE: " + unfit + "." });
                        locCounter++;
                        break;
                    }
                    MIXWord word = new MIXWord();
                    if (a != null)
                    {
                        word[0, 2] = a; word.Sign = a.Sign; word[3] = index; word[4] = f; word[5] = instr.OpCode;
                        assembly.Add(new MemoryCell { SourceLocation = LineNumber, Location = locCounter, Contents = word });
                    }
                    else
                    {
                        futureRefs.Add(new FutureReference { Symbol = FRefSymb, Field = f, Index = index, Location = locCounter, OpCode = instr.OpCode, SourceLocation = LineNumber });
                    }
                    
                    locCounter++;
                    break;
                case TokenType.ORIG:
                    tokStream = tokStream.Skip(1);
                    locCounter = WordValue();
                    break;
                case TokenType.CON:
                    tokStream = tokStream.Skip(1);
                    assembly.Add(new MemoryCell { SourceLocation = LineNumber, Location = locCounter, Contents = WordValue() });
                    locCounter++;
                    break;
                case TokenType.EQU:
                    tokStream = tokStream.Skip(1);
                    var val = WordValue();
                    if (!string.IsNullOrEmpty(lblText))
                        symbolTable[lblText] = val;
                    break;
                case TokenType.ALF:
                    tokStream = tokStream.Skip(1);
                    if (tokStream.First().Type != TokenType.STRING)
                        errors.Add(new ErrorInfo
                        {
                            Line = LineNumber,
                            Column = tokStream.First().ColumnNumber,
                            Text = "LINE: Expected: STRING CONSTANT."
                        });
                    else
                    {
                        string sc = tokStream.First().Text;

                        MIXWord w = new MIXWord();
                        for (byte i = 0; i < 5; i++)
                            w[(byte)(i + 1)] = MIXMachine.CHAR_TABLE[sc[i]];

                        assembly.Add(new MemoryCell { SourceLocation = LineNumber, Location = locCounter, Contents = w });
                        locCounter++;

                        tokStream = tokStream.Skip(1);
                    }
                    break;
                case TokenType.END:
                    if (null != StartLoc)
                        warnings.Add(new ErrorInfo
                        {
                            Line = LineNumber,
                            Column = tokStream.First().ColumnNumber,
                            Text = "LINE: Multiple appearances of the END directive."
                        });
                    var endColumn = tokStream.First().ColumnNumber;
                    tokStream = tokStream.Skip(1);

                    // The label on END denotes the location after the words still to be inserted,
                    // END's own operand included.
                    if (!string.IsNullOrEmpty(lblText))
                        symbolTable[lblText] = new MIXWord(locCounter + futureRefs
                            .Select(fr => fr.Symbol).Where(s => !symbolTable.ContainsKey(s)).Distinct().Count());

                    StartLoc = WordValue();
                    if (StartLoc.Value < 0 || StartLoc.Value > 3999)
                        errors.Add(new ErrorInfo
                        {
                            Line = LineNumber,
                            Column = endColumn,
                            Text = "LINE: The start location " + StartLoc.Value + " is outside memory."
                        });
                    insertionPoint = locCounter;
                    if (!string.IsNullOrEmpty(lblText))
                        endLabel = lblText;
                    break;
                default:
                    errors.Add(new ErrorInfo
                    {
                        Line = LineNumber,
                        Column = tokStream.First().ColumnNumber,
                        Text = string.Format("LINE: Parser panic! Don't know what to do with token {0}['{1}']",
                            tokStream.First().Type, tokStream.First().Text)
                    });
                    break;
            }
        }

        public void ParseProgram()
        {
            while (reader.Peek() != -1)
            {
                string line = reader.ReadLine();
                if (string.IsNullOrEmpty(line.Trim()) || line[0] == '*')
                {
                    LineNumber++;
                    continue;
                }

                Scanner s = new Scanner(LineNumber, line);
                try
                {
                    ParseLine(s);
                }
                catch (ScannerException e)
                {
                    errors.Add(new ErrorInfo
                    {
                        Column = e.ColumnNumber,
                        Line = e.LineNumber,
                        Text = "PROGRAM/SCANNER: " + e.Message
                    });
                }
                catch (InvalidOperationException)
                {
                    errors.Add(new ErrorInfo
                    {
                        Column = (byte)(line.Length - 1),
                        Line = LineNumber,
                        Text = "PROGRAM: Line ended unexpectedly"
                    });
                }
                catch (KeyNotFoundException)
                {
                    errors.Add(new ErrorInfo
                    {
                        Column = 0,
                        Line = LineNumber,
                        Text = "LINE: A character that is not in the MIX character set."
                    });
                }
                finally
                {
                    LineNumber++;
                }
            }

            if (StartLoc == null)
                errors.Add(new ErrorInfo
                {
                    Column = 0,
                    Line = LineNumber,
                    Text = "PROGRAM: End of file reached and no END directive was found."
                });

            // Fix the future references
            MakeFutureRefs();

            // Every word must be in memory: ORIG, the program itself and the inserted words.
            if (assembly.Any(c => c.Location < 0 || c.Location > 3999))
            {
                var outside = assembly.First(c => c.Location < 0 || c.Location > 3999);
                errors.Add(new ErrorInfo
                {
                    Column = 0,
                    Line = outside.SourceLocation,
                    Text = "PROGRAM: A word is placed at location " + outside.Location + ", outside memory."
                });
            }
        }

        private void MakeFutureRefs()
        {
            // Undefined symbols and literals are inserted just before END first,
            // so that a label on END denotes the location after them.
            foreach (var fr in futureRefs)
            {
                if (!symbolTable.ContainsKey(fr.Symbol))
                {
                    if (fr.Symbol.StartsWith("=", StringComparison.InvariantCultureIgnoreCase))
                    {
                        string literal = fr.Symbol.Substring(1, fr.Symbol.Length - 2);
                    var litVal = new MIXWord(literal.StartsWith("-") ? Sign.Negative : Sign.Positive,
                        int.Parse(literal.TrimStart('-')));
                        assembly.Add(new MemoryCell { Location = insertionPoint, SourceLocation = 0, Contents = litVal });
                    }
                    else
                        assembly.Add(new MemoryCell { Location = insertionPoint, SourceLocation = 0, Contents = new MIXWord() });

                    symbolTable.Add(fr.Symbol, new MIXWord(insertionPoint));
                    insertionPoint++;
                }
            }

            if (endLabel != null)
                symbolTable[endLabel] = new MIXWord(insertionPoint);

            foreach (var fr in futureRefs)
            {
                if (symbolTable[fr.Symbol].UnsignedValue > 4095)
                {
                    errors.Add(new ErrorInfo
                    {
                        Column = 0,
                        Line = fr.SourceLocation,
                        Text = "LINE: The address " + symbolTable[fr.Symbol].Value + " does not fit two bytes."
                    });
                    continue;
                }

                MIXWord word = new MIXWord();
                word[0, 2] = symbolTable[fr.Symbol];
                word.Sign = symbolTable[fr.Symbol].Sign;
                word[3] = fr.Index;
                word[4] = fr.Field;
                word[5] = fr.OpCode;

                assembly.Add(new MemoryCell { Location = fr.Location, SourceLocation = fr.SourceLocation, Contents = word });
            }
        }
    }
}