namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O registro de que a presidência da banca de importação confirmou que a importação das notas do ENEM da etapa terminou. Confirmar de
/// novo cria outro registro; este nunca é alterado, e se ele ainda vale se deduz do que foi registrado depois.
/// </summary>
public sealed class ConfirmacaoDaImportacaoDasNotas : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid ProcessoSeletivoId { get; private init; }

    /// <summary>Guardado por valor, sem chave estrangeira: a etapa pertence à configuração do processo.</summary>
    public Guid EtapaProcessoId { get; private init; }

    public Guid TipoFaseOrigemId { get; private init; }

    public Guid VersaoConfiguracaoId { get; private init; }

    public Guid BancaId { get; private init; }

    public DateTimeOffset ConfirmadaEm { get; private init; }

    public string ConfirmadaPorConta { get; private init; } = null!;

    public string? ConfirmadaPorNome { get; private init; }

    /// <summary>
    /// O resumo das entradas do cálculo no instante da confirmação; nulo quando algo impedia o cálculo. É formado de dado pessoal: não
    /// pode sair em consulta, mensagem nem registro técnico.
    /// </summary>
    public string? ResumoDasEntradas { get; private init; }

    // Construtor de materialização do EF Core.
    private ConfirmacaoDaImportacaoDasNotas()
    {
    }

    /// <exception cref="ArgumentException">
    /// Falta um identificador ou o instante, ou o resumo não é um SHA-256 em hexadecimal minúsculo.
    /// </exception>
    public static ConfirmacaoDaImportacaoDasNotas Registrar(
        Guid processoSeletivoId, Guid etapaProcessoId, OrigemDoAtoDaBanca origem, AutoriaDoRegistro autoria, string? resumoDasEntradas)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(etapaProcessoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(origem);
        ArgumentNullException.ThrowIfNull(autoria);
        ArgumentOutOfRangeException.ThrowIfEqual(autoria.RegistradoEm, default, nameof(autoria));
        ExigirResumoBemFormado(resumoDasEntradas);
        return new ConfirmacaoDaImportacaoDasNotas(processoSeletivoId, etapaProcessoId, origem, autoria, resumoDasEntradas);
    }

    private ConfirmacaoDaImportacaoDasNotas(
        Guid processoSeletivoId, Guid etapaProcessoId, OrigemDoAtoDaBanca origem, AutoriaDoRegistro autoria, string? resumoDasEntradas)
    {
        ProcessoSeletivoId = processoSeletivoId;
        EtapaProcessoId = etapaProcessoId;
        TipoFaseOrigemId = origem.TipoFaseOrigemId;
        VersaoConfiguracaoId = origem.VersaoConfiguracaoId;
        BancaId = origem.BancaId;
        // O banco guarda microssegundos; sem truncar, o instante lido de volta seria outro nas comparações.
        ConfirmadaEm = autoria.RegistradoEm.TruncadoEmMicrossegundos();
        ConfirmadaPorConta = autoria.RegistradoPor;
        ConfirmadaPorNome = autoria.RegistradoPorNome;
        ResumoDasEntradas = resumoDasEntradas;
    }

    private static void ExigirResumoBemFormado(string? resumoDasEntradas)
    {
        // A mensagem não repete o valor recebido, que é dado pessoal.
        if (resumoDasEntradas is not null && !HashCanonicalComputer.IsValidHashShape(resumoDasEntradas))
            throw new ArgumentException("O resumo das entradas deve ser um SHA-256 em hexadecimal minúsculo.", nameof(resumoDasEntradas));
    }
}
