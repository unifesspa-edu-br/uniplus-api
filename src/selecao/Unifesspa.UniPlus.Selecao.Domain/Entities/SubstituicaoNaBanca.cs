namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Linq.Expressions;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class SubstituicaoNaBanca : EntityBase
{
    private readonly byte[] _motivoCifrado = null!;

    public byte[] MotivoCifrado => (byte[])_motivoCifrado.Clone();
    public Guid BancaId { get; private set; }
    public Guid DesignacaoSubstituidaId { get; private set; }
    public Guid DesignacaoSubstitutaId { get; private set; }
    public DateTimeOffset IniciadaEm { get; private set; }
    public DateTimeOffset EncerradaEm { get; private set; }
    public DateTimeOffset RegistradaEm { get; private set; }
    public PeriodoDaSubstituicao Periodo => PeriodoDaSubstituicao.Reconstituir(IniciadaEm, EncerradaEm);
    public string RegistradaPorEmissor { get; private set; } = null!;
    public string RegistradaPorContaId { get; private set; } = null!;

    private SubstituicaoNaBanca() { }

    private SubstituicaoNaBanca(Guid bancaId, Guid designacaoSubstituidaId, Guid designacaoSubstitutaId,
        PeriodoDaSubstituicao periodo, PessoaDaBanca autora, TextoSensivelCifrado motivo, DateTimeOffset instanteDoAto)
    {
        BancaId = bancaId;
        DesignacaoSubstituidaId = designacaoSubstituidaId;
        DesignacaoSubstitutaId = designacaoSubstitutaId;
        IniciadaEm = periodo.Inicio;
        EncerradaEm = periodo.Fim;
        RegistradaEm = JanelaDeTempo.EmUtc(instanteDoAto)!.Value;
        RegistradaPorEmissor = autora.Emissor;
        RegistradaPorContaId = autora.ContaId;
        _motivoCifrado = motivo.ParaBytes();
    }

    public static SubstituicaoNaBanca Criar(Guid bancaId, Guid designacaoSubstituidaId, Guid designacaoSubstitutaId,
        PeriodoDaSubstituicao periodo, PessoaDaBanca autora, TextoSensivelCifrado motivo, DateTimeOffset instanteDoAto)
    {
        ValidarIdentificadores(bancaId, designacaoSubstituidaId, designacaoSubstitutaId);
        ArgumentNullException.ThrowIfNull(periodo);
        ArgumentNullException.ThrowIfNull(autora);
        ArgumentNullException.ThrowIfNull(motivo);
        ValidarDesignacoesEPeriodo(designacaoSubstituidaId, designacaoSubstitutaId, periodo);
        return new(bancaId, designacaoSubstituidaId, designacaoSubstitutaId, periodo, autora, motivo, instanteDoAto);
    }

    private static void ValidarIdentificadores(Guid bancaId, Guid designacaoSubstituidaId, Guid designacaoSubstitutaId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(bancaId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(designacaoSubstituidaId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(designacaoSubstitutaId, Guid.Empty);
    }

    private static void ValidarDesignacoesEPeriodo(Guid designacaoSubstituidaId, Guid designacaoSubstitutaId, PeriodoDaSubstituicao periodo)
    {
        if (designacaoSubstituidaId == designacaoSubstitutaId || periodo.EstaVazio)
        {
            throw new ArgumentException("A substituição exige designações diferentes e período válido.", nameof(periodo));
        }
    }

    public static Expression<Func<SubstituicaoNaBanca, bool>> EmCursoNoInstante(DateTimeOffset instante) =>
        substituicao => substituicao.IniciadaEm <= instante && instante < substituicao.EncerradaEm;

    public Result AnteciparFim(DateTimeOffset instanteDaOperacao)
    {
        instanteDaOperacao = JanelaDeTempo.EmUtc(instanteDaOperacao)!.Value;
        if (!Periodo.TemEfeitoApos(instanteDaOperacao))
        {
            return Result.Failure(ComposicaoDaBancaErrors.SubstituicaoSemEfeito(Id));
        }
        PeriodoDaSubstituicao periodo = Periodo.AnteciparFim(instanteDaOperacao);
        IniciadaEm = periodo.Inicio;
        EncerradaEm = periodo.Fim;
        return Result.Success();
    }
}
