using System.Text;

enum OperationKind
{
    Query,
    Mutation
}

enum ArgumentValueKind
{
    String,
    Int,
    Float,
    Boolean,
    Null,
    Variable
}

sealed record GraphqlArgumentValue(ArgumentValueKind Kind, object? Value);

sealed record GraphqlVariableDef(string Name, string TypeText, bool IsRequired);

sealed record GraphqlField(
    string? Alias,
    string Name,
    Dictionary<string, GraphqlArgumentValue> Arguments,
    List<GraphqlField>? Selection)
{
    public string ResponseKey => Alias ?? Name;
}

sealed record GraphqlOperation(
    OperationKind Kind,
    string? Name,
    List<GraphqlVariableDef> Variables,
    List<GraphqlField> Selection);

sealed class GraphqlSyntaxException(string message) : Exception(message);

/// <summary>
/// Bo phan tich cu phap de quy cho truy van va mutation GraphQL (BT2).
/// </summary>
sealed class GraphqlParser
{
    private readonly List<Token> _tokens;
    private int _index;

    private GraphqlParser(List<Token> tokens)
    {
        _tokens = tokens;
    }

    public static List<GraphqlOperation> ParseDocument(string source)
    {
        var tokens = Tokenize(source);
        var parser = new GraphqlParser(tokens);
        return parser.ParseOperations();
    }

    private Token Current => _index < _tokens.Count ? _tokens[_index] : Token.Eof;

    private string Peek => Current.Text;

    private List<GraphqlOperation> ParseOperations()
    {
        var operations = new List<GraphqlOperation>();

        while (Current.Kind != TokenKind.Eof)
        {
            operations.Add(ParseOperation());
        }

        if (operations.Count == 0)
            throw new GraphqlSyntaxException("Truy van GraphQL khong duoc rong.");

        return operations;
    }

    private GraphqlOperation ParseOperation()
    {
        if (Peek == "{")
        {
            var shorthandSelection = ParseSelectionSet();
            return new GraphqlOperation(OperationKind.Query, null, [], shorthandSelection);
        }

        if (Current.Kind != TokenKind.Name)
            throw new GraphqlSyntaxException($"Ky tu khong hop le '{Peek}'. Can 'query', 'mutation' hoac '{{'.");

        var opToken = Consume();
        var kind = opToken.Text switch
        {
            "query" => OperationKind.Query,
            "mutation" => OperationKind.Mutation,
            _ => throw new GraphqlSyntaxException($"Khong ho tro thao tac '{opToken.Text}'. Chi ho tro query va mutation.")
        };

        string? opName = null;
        if (Current.Kind == TokenKind.Name)
            opName = Consume().Text;

        var variables = Peek == "(" ? ParseVariableDefinitions() : [];
        var selection = ParseSelectionSet();

        return new GraphqlOperation(kind, opName, variables, selection);
    }

    private List<GraphqlVariableDef> ParseVariableDefinitions()
    {
        Expect("(");
        var definitions = new List<GraphqlVariableDef>();

        while (Peek != ")")
        {
            if (Current.Kind == TokenKind.Eof)
                throw new GraphqlSyntaxException("Truy van ket thuc dot ngot.");

            Expect("$");
            var name = ExpectName("Ten bien");
            Expect(":");

            var typeBuilder = new StringBuilder();
            while (Peek == "[")
                typeBuilder.Append(Consume().Text);

            typeBuilder.Append(ExpectName($"Kieu du lieu cho bien '${name}'"));
            if (Peek == "!")
                typeBuilder.Append(Consume().Text);

            while (Peek == "]")
            {
                typeBuilder.Append(Consume().Text);
                if (Peek == "!")
                    typeBuilder.Append(Consume().Text);
            }

            var typeText = typeBuilder.ToString();
            if (string.IsNullOrWhiteSpace(typeText))
                throw new GraphqlSyntaxException($"Thieu kieu du lieu cho bien '${name}'.");

            definitions.Add(new GraphqlVariableDef(name, typeText, typeText.EndsWith('!')));
        }

        Expect(")");
        return definitions;
    }

    private List<GraphqlField> ParseSelectionSet()
    {
        Expect("{");
        var fields = new List<GraphqlField>();

        while (Peek != "}")
        {
            if (Current.Kind == TokenKind.Eof)
                throw new GraphqlSyntaxException("Truy van ket thuc dot ngot.");

            fields.Add(ParseField());
        }

        Expect("}");
        if (fields.Count == 0)
            throw new GraphqlSyntaxException("Tap chon '{ }' khong duoc rong.");

        return fields;
    }

    private GraphqlField ParseField()
    {
        var first = ExpectName("Ten truong");
        string? alias = null;
        var name = first;

        if (Peek == ":")
        {
            Consume();
            alias = first;
            name = ExpectName("Ten truong sau bi danh");
        }

        var arguments = Peek == "(" ? ParseArguments() : new Dictionary<string, GraphqlArgumentValue>(StringComparer.Ordinal);
        var selection = Peek == "{" ? ParseSelectionSet() : null;

        return new GraphqlField(alias, name, arguments, selection);
    }

    private Dictionary<string, GraphqlArgumentValue> ParseArguments()
    {
        Expect("(");
        var args = new Dictionary<string, GraphqlArgumentValue>(StringComparer.Ordinal);

        while (Peek != ")")
        {
            if (Current.Kind == TokenKind.Eof)
                throw new GraphqlSyntaxException("Truy van ket thuc dot ngot.");

            var argName = ExpectName("Ten tham so");
            Expect(":");
            var argValue = ParseValue();
            args[argName] = argValue;
        }

        Expect(")");
        return args;
    }

    private GraphqlArgumentValue ParseValue()
    {
        if (Current.Kind == TokenKind.Eof)
            throw new GraphqlSyntaxException("Truy van ket thuc dot ngot.");

        if (Peek == "$")
        {
            Consume();
            var varName = ExpectName("Ten bien");
            return new GraphqlArgumentValue(ArgumentValueKind.Variable, varName);
        }

        var token = Consume();
        return token.Kind switch
        {
            TokenKind.String => new GraphqlArgumentValue(ArgumentValueKind.String, token.Text),
            TokenKind.Int => new GraphqlArgumentValue(ArgumentValueKind.Int, int.Parse(token.Text)),
            TokenKind.Float => new GraphqlArgumentValue(ArgumentValueKind.Float, double.Parse(token.Text, System.Globalization.CultureInfo.InvariantCulture)),
            TokenKind.Name when token.Text == "true" => new GraphqlArgumentValue(ArgumentValueKind.Boolean, true),
            TokenKind.Name when token.Text == "false" => new GraphqlArgumentValue(ArgumentValueKind.Boolean, false),
            TokenKind.Name when token.Text == "null" => new GraphqlArgumentValue(ArgumentValueKind.Null, null),
            _ => throw new GraphqlSyntaxException($"Gia tri tham so khong hop le '{token.Text}'.")
        };
    }

    private Token Consume()
    {
        var token = Current;
        _index++;
        return token;
    }

    private void Expect(string expected)
    {
        if (Current.Kind == TokenKind.Eof)
            throw new GraphqlSyntaxException("Truy van ket thuc dot ngot.");

        if (Peek != expected)
            throw new GraphqlSyntaxException($"Can '{expected}' nhung gap '{Peek}'.");

        _index++;
    }

    private string ExpectName(string context)
    {
        if (Current.Kind == TokenKind.Eof)
            throw new GraphqlSyntaxException("Truy van ket thuc dot ngot.");

        if (Current.Kind != TokenKind.Name)
            throw new GraphqlSyntaxException($"{context} khong hop le: '{Peek}'.");

        return Consume().Text;
    }

    private static List<Token> Tokenize(string source)
    {
        var tokens = new List<Token>();
        var i = 0;

        while (i < source.Length)
        {
            var c = source[i];

            if (char.IsWhiteSpace(c) || c == ',')
            {
                i++;
                continue;
            }

            if (c == '#')
            {
                while (i < source.Length && source[i] != '\n')
                    i++;
                continue;
            }

            if (c is '{' or '}' or '(' or ')' or ':' or '$' or '!' or '[' or ']')
            {
                tokens.Add(new Token(TokenKind.Punctuator, c.ToString()));
                i++;
                continue;
            }

            if (c == '"')
            {
                i++;
                var sb = new StringBuilder();
                var closed = false;
                while (i < source.Length)
                {
                    if (source[i] == '\\' && i + 1 < source.Length)
                    {
                        sb.Append(source[i + 1] switch
                        {
                            'n' => '\n',
                            'r' => '\r',
                            't' => '\t',
                            '"' => '"',
                            '\\' => '\\',
                            var other => other
                        });
                        i += 2;
                        continue;
                    }

                    if (source[i] == '"')
                    {
                        closed = true;
                        i++;
                        break;
                    }

                    sb.Append(source[i]);
                    i++;
                }

                if (!closed)
                    throw new GraphqlSyntaxException("Truy van ket thuc dot ngot.");

                tokens.Add(new Token(TokenKind.String, sb.ToString()));
                continue;
            }

            if (c == '-' || char.IsDigit(c))
            {
                var start = i;
                if (c == '-')
                    i++;
                var hasDot = false;
                while (i < source.Length && (char.IsDigit(source[i]) || (source[i] == '.' && !hasDot)))
                {
                    if (source[i] == '.')
                        hasDot = true;
                    i++;
                }

                var num = source[start..i];
                if (num == "-")
                    throw new GraphqlSyntaxException("So am khong hop le '-'.");

                tokens.Add(new Token(hasDot ? TokenKind.Float : TokenKind.Int, num));
                continue;
            }

            if (char.IsLetter(c) || c == '_')
            {
                var start = i;
                while (i < source.Length && (char.IsLetterOrDigit(source[i]) || source[i] == '_'))
                    i++;

                tokens.Add(new Token(TokenKind.Name, source[start..i]));
                continue;
            }

            throw new GraphqlSyntaxException($"Ky tu khong hop le '{c}'.");
        }

        return tokens;
    }

    private enum TokenKind
    {
        Name,
        Int,
        Float,
        String,
        Punctuator,
        Eof
    }

    private sealed record Token(TokenKind Kind, string Text)
    {
        public static readonly Token Eof = new(TokenKind.Eof, string.Empty);
    }
}
