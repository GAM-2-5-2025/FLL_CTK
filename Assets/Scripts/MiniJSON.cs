// MiniJSON: minimal JSON parser (public domain style)
// Returns Dictionary<string, object> / List<object> / string / double / bool / null
// Adapted for Unity usage.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

public static class MiniJSON
{
    public static object Deserialize(string json)
    {
        if (json == null) return null;
        return Parser.Parse(json);
    }

    sealed class Parser : IDisposable
    {
        const string WORD_BREAK = "{}[],:\"";
        readonly StringReader json;

        Parser(string jsonString) { json = new StringReader(jsonString); }
        public static object Parse(string jsonString)
        {
            using var instance = new Parser(jsonString);
            return instance.ParseValue();
        }

        public void Dispose() { json.Dispose(); }

        enum TOKEN
        {
            NONE, CURLY_OPEN, CURLY_CLOSE, SQUARED_OPEN, SQUARED_CLOSE,
            COLON, COMMA, STRING, NUMBER, TRUE, FALSE, NULL
        }

        object ParseValue()
        {
            TOKEN token = NextToken;
            return token switch
            {
                TOKEN.STRING => ParseString(),
                TOKEN.NUMBER => ParseNumber(),
                TOKEN.CURLY_OPEN => ParseObject(),
                TOKEN.SQUARED_OPEN => ParseArray(),
                TOKEN.TRUE => true,
                TOKEN.FALSE => false,
                TOKEN.NULL => null,
                _ => null
            };
        }

        Dictionary<string, object> ParseObject()
        {
            var table = new Dictionary<string, object>();

            // consume '{'
            json.Read();

            while (true)
            {
                switch (NextToken)
                {
                    case TOKEN.NONE:
                        return null;
                    case TOKEN.COMMA:
                        json.Read();
                        continue;
                    case TOKEN.CURLY_CLOSE:
                        json.Read();
                        return table;
                    default:
                        // key
                        string name = ParseString();
                        if (name == null) return null;

                        // :
                        if (NextToken != TOKEN.COLON) return null;
                        json.Read();

                        // value
                        table[name] = ParseValue();
                        break;
                }
            }
        }

        List<object> ParseArray()
        {
            var array = new List<object>();

            // consume '['
            json.Read();

            var parsing = true;
            while (parsing)
            {
                TOKEN token = NextToken;
                switch (token)
                {
                    case TOKEN.NONE:
                        return null;
                    case TOKEN.COMMA:
                        json.Read();
                        break;
                    case TOKEN.SQUARED_CLOSE:
                        json.Read();
                        parsing = false;
                        break;
                    default:
                        array.Add(ParseValue());
                        break;
                }
            }
            return array;
        }

        string ParseString()
        {
            var s = new StringBuilder();
            char c;

            // consume '"'
            json.Read();

            bool parsing = true;
            while (parsing)
            {
                if (json.Peek() == -1) break;

                c = NextChar;
                switch (c)
                {
                    case '"':
                        parsing = false;
                        break;
                    case '\\':
                        if (json.Peek() == -1) parsing = false;
                        else
                        {
                            c = NextChar;
                            switch (c)
                            {
                                case '"': s.Append('"'); break;
                                case '\\': s.Append('\\'); break;
                                case '/': s.Append('/'); break;
                                case 'b': s.Append('\b'); break;
                                case 'f': s.Append('\f'); break;
                                case 'n': s.Append('\n'); break;
                                case 'r': s.Append('\r'); break;
                                case 't': s.Append('\t'); break;
                                case 'u':
                                    var hex = new char[4];
                                    for (int i = 0; i < 4; i++) hex[i] = NextChar;
                                    s.Append((char)Convert.ToInt32(new string(hex), 16));
                                    break;
                            }
                        }
                        break;
                    default:
                        s.Append(c);
                        break;
                }
            }
            return s.ToString();
        }

        object ParseNumber()
        {
            string number = NextWord;
            if (number.IndexOf('.') != -1 || number.IndexOf('e') != -1 || number.IndexOf('E') != -1)
            {
                if (double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                    return d;
                return 0d;
            }
            if (long.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
                return (double)l; // keep as double for simplicity
            return 0d;
        }

        void EatWhitespace()
        {
            while (char.IsWhiteSpace(PeekChar))
            {
                json.Read();
                if (json.Peek() == -1) break;
            }
        }

        char PeekChar => Convert.ToChar(json.Peek());
        char NextChar => Convert.ToChar(json.Read());

        string NextWord
        {
            get
            {
                var word = new StringBuilder();
                while (json.Peek() != -1 && !IsWordBreak(PeekChar))
                    word.Append(NextChar);
                return word.ToString();
            }
        }

        TOKEN NextToken
        {
            get
            {
                EatWhitespace();
                if (json.Peek() == -1) return TOKEN.NONE;

                switch (PeekChar)
                {
                    case '{': return TOKEN.CURLY_OPEN;
                    case '}': return TOKEN.CURLY_CLOSE;
                    case '[': return TOKEN.SQUARED_OPEN;
                    case ']': return TOKEN.SQUARED_CLOSE;
                    case ',': return TOKEN.COMMA;
                    case '"': return TOKEN.STRING;
                    case ':': return TOKEN.COLON;
                    case '0':
                    case '1':
                    case '2':
                    case '3':
                    case '4':
                    case '5':
                    case '6':
                    case '7':
                    case '8':
                    case '9':
                    case '-': return TOKEN.NUMBER;
                }

                string word = NextWord;
                return word switch
                {
                    "false" => TOKEN.FALSE,
                    "true" => TOKEN.TRUE,
                    "null" => TOKEN.NULL,
                    _ => TOKEN.NONE
                };
            }
        }

        static bool IsWordBreak(char c) => char.IsWhiteSpace(c) || WORD_BREAK.IndexOf(c) != -1;

        sealed class StringReader : IDisposable
        {
            readonly string s;
            int pos;

            public StringReader(string s) { this.s = s; pos = 0; }
            public int Peek() => pos < s.Length ? s[pos] : -1;
            public int Read() => pos < s.Length ? s[pos++] : -1;
            public void Dispose() { }
        }
    }
}
