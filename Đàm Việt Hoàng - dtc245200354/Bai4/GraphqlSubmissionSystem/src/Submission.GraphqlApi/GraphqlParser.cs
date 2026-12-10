using System.Globalization;
using System.Text;

namespace Submission.GraphqlApi;

public enum OperationType
{
    Query,
    Mutation
}

public sealed record GraphqlDocument(
    OperationType Operation,
    string? OperationName,
    IReadOnlyList<VariableDefinition> Variables,
    IReadOnlyList<GraphqlField> SelectionSet);

public sealed record VariableDefinition(string Name, string TypeName, bool IsRequired);

public sealed record GraphqlField(
    string Name,
    string? Alias,
    IReadOnlyDictionary<string, GraphqlValue> Arguments,
    IReadOnlyList<GraphqlField>? SelectionSet)
{
    public string ResponseKey => Alias ?? Name;
}

public abstract record GraphqlValue
{
    public sealed record IntValue(int Value) : GraphqlValue;
    public sealed record StringValue(string Value) : GraphqlValue;
    public sealed record BoolValue(bool Value) : GraphqlValue;
    public sealed record NullValue() : GraphqlValue;
    public sealed record VariableRef(string Name) : GraphqlValue;
}

public sealed class GraphqlSyntaxException(string message) : Exception(message);

public sealed class GraphqlParser
{
    private readonly List<Token> _tokens;
    private int _pos;

    private GraphqlParser(List<Token> tokens) => _tokens = tokens;

    public static GraphqlDocument Parse(string query)
    {
        var tokens = Tokenize(query);
        var parser = new GraphqlParser(tokens);
        return parser.ParseDocument();
    }

    private Token Current => _pos < _tokens.Count ? _tokens[_pos] : Token.Eof;
    private Token Peek(int offset = 1) => (_pos + offset) < _tokens.Count ? _tokens[_pos + offset] : Token.Eof;

    private Token Consume(TokenKind expectedKind, string? expectedValue = null)
    {
        var tok = Current;
        if (tok.Kind == TokenKind.Eof)
            throw new GraphqlSyntaxException("Loi cu phap: Truy van ket thuc dot ngot.");

        if (tok.Kind != expectedKind || (expectedValue is not null && tok.Text != expectedValue))
            throw new GraphqlSyntaxException(
                $"Loi cu phap: Can '{expectedValue ?? expectedKind.ToString()}' nhung gap '{tok.Text}'.");

        _pos++;
        return tok;
    }

    private GraphqlDocument ParseDocument()
    {
        if (Current.Kind == TokenKind.Eof)
            throw new GraphqlSyntaxException("Truy van GraphQL khong duoc rong.");

        var operation = OperationType.Query;
        string? operationName = null;
        var variables = new List<VariableDefinition>();

        if (Current.Kind == TokenKind.Name && (Current.Text == "query" || Current.Text == "mutation"))
        {
            operation = Current.Text == "mutation" ? OperationType.Mutation : OperationType.Query;
            _pos++;

            if (Current.Kind == TokenKind.Name)
            {
                operationName = Current.Text;
                _pos++;
            }

            if (Current.Kind == TokenKind.Punct && Current.Text == "(")
            {
                variables = ParseVariableDefinitions();
            }
        }
        else if (Current.Kind != TokenKind.Punct || Current.Text != "{")
        {
            throw new GraphqlSyntaxException(
                $"Loi cu phap: Truy van phai bat dau bang 'query', 'mutation' hoac '{{', nhung gap '{Current.Text}'.");
        }

        var selectionSet = ParseSelectionSet();

        if (Current.Kind != TokenKind.Eof)
            throw new GraphqlSyntaxException($"Loi cu phap: Ky tu thua '{Current.Text}' sau truy van.");

        return new GraphqlDocument(operation, operationName, variables, selectionSet);
    }

    private List<VariableDefinition> ParseVariableDefinitions()
    {
        Consume(TokenKind.Punct, "(");
        var vars = new List<VariableDefinition>();

        while (Current.Kind != TokenKind.Punct || Current.Text != ")")
        {
            if (Current.Kind == TokenKind.Eof)
                throw new GraphqlSyntaxException("Loi cu phap: Truy van ket thuc dot ngot trong khai bao bien.");

            Consume(TokenKind.Punct, "$");
            var name = Consume(TokenKind.Name).Text;
            Consume(TokenKind.Punct, ":");
            var typeName = Consume(TokenKind.Name).Text;
            var isRequired = false;
            if (Current.Kind == TokenKind.Punct && Current.Text == "!")
            {
                isRequired = true;
                _pos++;
            }

            vars.Add(new VariableDefinition(name, typeName, isRequired));
        }

        Consume(TokenKind.Punct, ")");
        if (vars.Count == 0)
            throw new GraphqlSyntaxException("Loi cu phap: Danh sach bien '()' khong duoc rong.");

        return vars;
    }

    private List<GraphqlField> ParseSelectionSet()
    {
        Consume(TokenKind.Punct, "{");
        var fields = new List<GraphqlField>();

        while (Current.Kind != TokenKind.Punct || Current.Text != "}")
        {
            if (Current.Kind == TokenKind.Eof)
                throw new GraphqlSyntaxException("Loi cu phap: Truy van ket thuc dot ngot.");

            fields.Add(ParseField());
        }

        Consume(TokenKind.Punct, "}");
        if (fields.Count == 0)
            throw new GraphqlSyntaxException("Loi cu phap: Tap chon '{}' khong duoc rong.");

        return fields;
    }

    private GraphqlField ParseField()
    {
        var first = Consume(TokenKind.Name).Text;
        string? alias = null;
        string name = first;

        if (Current.Kind == TokenKind.Punct && Current.Text == ":")
        {
            _pos++;
            alias = first;
            name = Consume(TokenKind.Name).Text;
        }

        var args = new Dictionary<string, GraphqlValue>(StringComparer.Ordinal);
        if (Current.Kind == TokenKind.Punct && Current.Text == "(")
        {
            args = ParseArguments();
        }

        List<GraphqlField>? selectionSet = null;
        if (Current.Kind == TokenKind.Punct && Current.Text == "{")
        {
            selectionSet = ParseSelectionSet();
        }

        return new GraphqlField(name, alias, args, selectionSet);
    }

    private Dictionary<string, GraphqlValue> ParseArguments()
    {
        Consume(TokenKind.Punct, "(");
        var args = new Dictionary<string, GraphqlValue>(StringComparer.Ordinal);

        while (Current.Kind != TokenKind.Punct || Current.Text != ")")
        {
            if (Current.Kind == TokenKind.Eof)
                throw new GraphqlSyntaxException("Loi cu phap: Truy van ket thuc dot ngot trong danh sach tham so.");

            var argName = Consume(TokenKind.Name).Text;
            Consume(TokenKind.Punct, ":");
            args[argName] = ParseValue();
        }

        Consume(TokenKind.Punct, ")");
        return args;
    }

    private GraphqlValue ParseValue()
    {
        var tok = Current;
        if (tok.Kind == TokenKind.Eof)
            throw new GraphqlSyntaxException("Loi cu phap: Truy van ket thuc dot ngot khi doc gia tri.");

        if (tok.Kind == TokenKind.Punct && tok.Text == "$")
        {
            _pos++;
            var varName = Consume(TokenKind.Name).Text;
            return new GraphqlValue.VariableRef(varName);
        }

        if (tok.Kind == TokenKind.String)
        {
            _pos++;
            return new GraphqlValue.StringValue(tok.Text);
        }

        if (tok.Kind == TokenKind.Int)
        {
            _pos++;
            if (!int.TryParse(tok.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intVal))
                throw new GraphqlSyntaxException($"Loi cu phap: So nguyen khong hop le '{tok.Text}'.");
            return new GraphqlValue.IntValue(intVal);
        }

        if (tok.Kind == TokenKind.Name)
        {
            _pos++;
            return tok.Text switch
            {
                "true" => new GraphqlValue.BoolValue(true),
                "false" => new GraphqlValue.BoolValue(false),
                "null" => new GraphqlValue.NullValue(),
                _ => throw new GraphqlSyntaxException(
                    $"Loi cu phap: Gia tri '{tok.Text}' khong hop le (chuoi phai dat trong dau ngoac kep).")
            };
        }

        throw new GraphqlSyntaxException($"Loi cu phap: Khong hieu gia tri '{tok.Text}'.");
    }

    private static List<Token> Tokenize(string input)
    {
        var tokens = new List<Token>();
        int i = 0;

        while (i < input.Length)
        {
            char c = input[i];

            // Whitespace or insignificant comma in GraphQL
            if (char.IsWhiteSpace(c) || c == ',')
            {
                i++;
                continue;
            }

            // Comment
            if (c == '#')
            {
                while (i < input.Length && input[i] != '\n')
                    i++;
                continue;
            }

            // Punctuators
            if (c is '{' or '}' or '(' or ')' or ':' or '$' or '!' or '[' or ']')
            {
                tokens.Add(new Token(TokenKind.Punct, c.ToString()));
                i++;
                continue;
            }

            // String literal
            if (c == '"')
            {
                i++;
                var sb = new StringBuilder();
                var closed = false;
                while (i < input.Length)
                {
                    if (input[i] == '\\' && i + 1 < input.Length)
                    {
                        i++;
                        sb.Append(input[i] switch
                        {
                            'n' => '\n',
                            'r' => '\r',
                            't' => '\t',
                            '"' => '"',
                            '\\' => '\\',
                            var other => other
                        });
                        i++;
                        continue;
                    }

                    if (input[i] == '"')
                    {
                        closed = true;
                        i++;
                        break;
                    }

                    sb.Append(input[i]);
                    i++;
                }

                if (!closed)
                    throw new GraphqlSyntaxException("Loi cu phap: Chuoi khong co dau ngoac kep dong.");

                tokens.Add(new Token(TokenKind.String, sb.ToString()));
                continue;
            }

            // Integer (optionally negative)
            if (char.IsDigit(c) || (c == '-' && i + 1 < input.Length && char.IsDigit(input[i + 1])))
            {
                int start = i;
                if (c == '-') i++;
                while (i < input.Length && char.IsDigit(input[i]))
                    i++;
                tokens.Add(new Token(TokenKind.Int, input[start..i]));
                continue;
            }

            // Name / identifier
            if (char.IsLetter(c) || c == '_')
            {
                int start = i;
                while (i < input.Length && (char.IsLetterOrDigit(input[i]) || input[i] == '_'))
                    i++;
                tokens.Add(new Token(TokenKind.Name, input[start..i]));
                continue;
            }

            throw new GraphqlSyntaxException($"Loi cu phap: Ky tu khong hop le '{c}'.");
        }

        return tokens;
    }

    private enum TokenKind { Name, Int, String, Punct, Eof }
    private readonly record struct Token(TokenKind Kind, string Text)
    {
        public static readonly Token Eof = new(TokenKind.Eof, "<EOF>");
    }
}
