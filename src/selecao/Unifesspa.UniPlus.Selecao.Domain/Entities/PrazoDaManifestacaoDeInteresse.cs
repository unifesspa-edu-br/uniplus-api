namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>
/// O prazo que a equipe definiu para a manifestação de interesse de uma chamada (UNI-REQ-0503). O registro nunca muda:
/// a alteração grava outro, que aponta o substituído.
/// </summary>
public sealed class PrazoDaManifestacaoDeInteresse : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid ProcessoSeletivoId { get; private init; }

    /// <summary>A versão da configuração publicada que valia quando a chamada teve o primeiro prazo; a alteração a conserva.</summary>
    public Guid VersaoConfiguracaoId { get; private init; }

    /// <summary>
    /// A fase organizada em chamadas em que a chamada teve o primeiro prazo; a alteração a conserva. Só a unidade responsável por
    /// ela altera e consulta o prazo.
    /// </summary>
    public ChaveLocal FaseChave { get; private init; }

    public NumeroDaChamada NumeroDaChamada { get; private init; } = null!;
    public DateTimeOffset Inicio { get; private init; }
    public DateTimeOffset Fim { get; private init; }
    public string DefinidoPor { get; private init; } = null!;
    public DateTimeOffset DefinidoEm { get; private init; }
    public Guid? SubstituiId { get; private init; }

    public PeriodoDaManifestacao Periodo => PeriodoDaManifestacao.Reidratar(Inicio, Fim);

    private PrazoDaManifestacaoDeInteresse() { }

    /// <summary>Define o primeiro prazo da chamada.</summary>
    public static PrazoDaManifestacaoDeInteresse Definir(
        Guid processoSeletivoId, Guid versaoConfiguracaoId, ChaveLocal faseChave, PrazoDaManifestacaoConferido conferido,
        string definidoPor, DateTimeOffset definidoEm)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(versaoConfiguracaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(faseChave, default);
        ArgumentNullException.ThrowIfNull(conferido);
        ArgumentException.ThrowIfNullOrWhiteSpace(definidoPor);
        ArgumentOutOfRangeException.ThrowIfEqual(definidoEm, default);

        return new(processoSeletivoId, versaoConfiguracaoId, faseChave, conferido, definidoPor, definidoEm, substituiId: null);
    }

    /// <summary>
    /// Altera este prazo com um registro novo, que o substitui e conserva o processo, a chamada, a fase e a versão da
    /// configuração que valia quando a chamada teve o primeiro prazo.
    /// </summary>
    /// <returns>O registro novo, ou nulo quando o período é igual ao atual e não há o que gravar.</returns>
    public PrazoDaManifestacaoDeInteresse? Alterar(PeriodoDaManifestacao periodo, string definidoPor, DateTimeOffset definidoEm)
    {
        ArgumentNullException.ThrowIfNull(periodo);
        ArgumentException.ThrowIfNullOrWhiteSpace(definidoPor);
        ArgumentOutOfRangeException.ThrowIfEqual(definidoEm, default);

        return periodo == Periodo
            ? null
            : new(ProcessoSeletivoId, VersaoConfiguracaoId, FaseChave, new(NumeroDaChamada, periodo), definidoPor, definidoEm, Id);
    }

    private PrazoDaManifestacaoDeInteresse(Guid processoSeletivoId, Guid versaoConfiguracaoId, ChaveLocal faseChave,
        PrazoDaManifestacaoConferido conferido, string definidoPor, DateTimeOffset definidoEm, Guid? substituiId)
    {
        ProcessoSeletivoId = processoSeletivoId;
        VersaoConfiguracaoId = versaoConfiguracaoId;
        FaseChave = faseChave;
        NumeroDaChamada = conferido.NumeroDaChamada;
        Inicio = conferido.Periodo.Inicio;
        Fim = conferido.Periodo.Fim;
        DefinidoPor = definidoPor;
        DefinidoEm = definidoEm;
        SubstituiId = substituiId;
    }
}
