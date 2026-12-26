namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Como a sessão estava antes de uma alteração, com quem a fez e quando. Não se altera nem se exclui.</summary>
public sealed class AlteracaoDaSessao : IForensicEntity
{
    public Guid Id { get; private init; }
    public Guid SessaoId { get; private init; }

    /// <summary>A posição entre as alterações da sessão, a partir de 1.</summary>
    public int Numero { get; private init; }

    public DateTimeOffset InicioAnterior { get; private init; }
    public DateTimeOffset TerminoAnterior { get; private init; }
    public string? LocalAnterior { get; private init; }
    public LinkDaSalaCifrado? LinkDaEntrevistaAnterior { get; private init; }
    public LinkDaSalaCifrado? LinkDaDiscussaoAnterior { get; private init; }

    /// <summary>Por que a sessão foi remarcada com presença já registrada; nulo quando ninguém a tinha.</summary>
    public TextoSensivelCifrado? MotivoDaRemarcacao { get; private init; }

    /// <summary>Quem alterou; nulo, como a conta, quando foi o sistema.</summary>
    public string? AlteradaPorEmissor { get; private init; }

    public string? AlteradaPorContaId { get; private init; }
    public DateTimeOffset AlteradaEm { get; private init; }

    // Leitura pelo EF Core.
    private AlteracaoDaSessao() { }

    // Como a sessão estava antes da alteração.
    private AlteracaoDaSessao(SessaoAgendada sessao)
    {
        Id = Guid.CreateVersion7();
        SessaoId = sessao.Id;
        Numero = sessao.NumeroDaUltimaAlteracao + 1;
        InicioAnterior = sessao.IniciaEm;
        TerminoAnterior = sessao.TerminaEm;
        LocalAnterior = sessao.Local;
        LinkDaEntrevistaAnterior = sessao.LinkDaEntrevista;
        LinkDaDiscussaoAnterior = sessao.LinkDaDiscussao;
    }

    /// <summary>Copia a sessão como ela está. A raiz chama antes de mudar os dados.</summary>
    public static AlteracaoDaSessao Registrar(SessaoAgendada sessao, PessoaDaBanca? autor, DateTimeOffset instante,
        TextoSensivelCifrado? motivoDaRemarcacao = null)
    {
        ArgumentNullException.ThrowIfNull(sessao);
        return new(sessao)
        {
            AlteradaPorEmissor = autor?.Emissor,
            AlteradaPorContaId = autor?.ContaId,
            AlteradaEm = instante,
            MotivoDaRemarcacao = motivoDaRemarcacao,
        };
    }
}
