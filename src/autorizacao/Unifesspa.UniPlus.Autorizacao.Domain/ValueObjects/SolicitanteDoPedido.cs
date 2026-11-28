namespace Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;

/// <summary>
/// Quem pediu o acesso, como o token dele o trouxe quando pediu. O e-mail é o verificado do token e serve só para avisá-lo do
/// desfecho; o nome informa quem lê a trilha. Nunca carrega CPF.
/// </summary>
public sealed record SolicitanteDoPedido
{
    public string Emissor { get; private init; } = string.Empty;

    public string ContaId { get; private init; } = string.Empty;

    public string? Nome { get; private init; }

    /// <summary>E-mail verificado do token do solicitante, em minúsculas; sempre presente, pois pedir acesso o exige.</summary>
    public string Email { get; private init; } = string.Empty;

    public Identidade Identidade => new(Emissor, ContaId, Nome);

    // Construtor de materialização do EF Core.
    private SolicitanteDoPedido()
    {
    }

    /// <summary>
    /// Monta o solicitante a partir do token. A criação do pedido já recusa a sessão sem e-mail institucional verificado; chegar
    /// aqui sem ele é erro de programação, e não há solicitante sem e-mail.
    /// </summary>
    internal static SolicitanteDoPedido De(PessoaNoToken pessoa)
    {
        ArgumentNullException.ThrowIfNull(pessoa);

        string email = pessoa.EmailVerificadoNormalizado
            ?? throw new InvalidOperationException("O solicitante do pedido exige e-mail verificado.");

        return new SolicitanteDoPedido
        {
            Emissor = pessoa.Identidade.Emissor,
            ContaId = pessoa.Identidade.ContaId,
            Nome = NomeDeExibicao.Normalizar(pessoa.Nome),
            Email = email,
        };
    }

    public bool Eh(Identidade identidade) => Identidade == identidade;
}
