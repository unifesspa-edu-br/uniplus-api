namespace Unifesspa.UniPlus.Autorizacao.Domain.Entities;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;

/// <summary>
/// O aceite do Termo de Confidencialidade e Responsabilidade pelo beneficiário do pedido: quem aceitou, quando, e a versão e o resumo do texto
/// apresentado, copiados para que a evidência se leia sem consultar a versão. Só se acrescenta, nunca se altera: é
/// evidência forense (ADR-0063). É assinatura eletrônica simples, autenticada pelo login institucional (ADR-0162), e não
/// grava dado de rede.
/// </summary>
public sealed class AceiteDoTermoDeConfidencialidade : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid? PedidoId { get; private init; }

    public IReadOnlyList<Guid> ConcessoesCobertas { get; private init; } = Array.Empty<Guid>();

    public Guid VersaoDoTermoDeConfidencialidadeId { get; private init; }

    public int Numero { get; private init; }

    public string Resumo { get; private init; } = string.Empty;

    public string PessoaEmissor { get; private init; } = string.Empty;

    public string PessoaContaId { get; private init; } = string.Empty;

    public string? PessoaNome { get; private init; }

    public DateTimeOffset AceitoEm { get; private init; }

    public Identidade Pessoa => new(PessoaEmissor, PessoaContaId, PessoaNome);

    // Construtor de materialização do EF Core.
    private AceiteDoTermoDeConfidencialidade()
    {
    }

    public static AceiteDoTermoDeConfidencialidade RegistrarNoUso(
        VersaoDoTermoDeConfidencialidade versao, Identidade pessoa, IReadOnlyCollection<Guid> concessoes, DateTimeOffset instante)
    {
        ExigirDadosDoAceiteNoUso(versao, pessoa, concessoes);
        return new AceiteDoTermoDeConfidencialidade
        {
            VersaoDoTermoDeConfidencialidadeId = versao.Id,
            Numero = versao.Numero,
            Resumo = versao.Resumo,
            PessoaEmissor = pessoa.Emissor,
            PessoaContaId = pessoa.ContaId,
            PessoaNome = pessoa.Nome,
            AceitoEm = instante,
            ConcessoesCobertas = Array.AsReadOnly(concessoes.ToArray()),
        };
    }

    private static void ExigirDadosDoAceiteNoUso(VersaoDoTermoDeConfidencialidade versao, Identidade pessoa, IReadOnlyCollection<Guid> concessoes)
    {
        ArgumentNullException.ThrowIfNull(versao);
        ArgumentNullException.ThrowIfNull(pessoa);
        ArgumentNullException.ThrowIfNull(concessoes);
        if (concessoes.Count == 0)
        {
            throw new ArgumentException("O aceite no uso exige ao menos uma concessão.", nameof(concessoes));
        }
    }

    internal static AceiteDoTermoDeConfidencialidade Registrar(Guid pedidoId, TermoFixado termo, Identidade pessoa, DateTimeOffset instante) =>
        new()
        {
            PedidoId = pedidoId,
            VersaoDoTermoDeConfidencialidadeId = termo.VersaoId,
            Numero = termo.Numero,
            Resumo = termo.Resumo,
            PessoaEmissor = pessoa.Emissor,
            PessoaContaId = pessoa.ContaId,
            PessoaNome = pessoa.Nome,
            AceitoEm = instante,
        };
}
