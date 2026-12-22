namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O recurso que a fase abre, contra a decisão de cada etapa dela, ou da própria fase. A decisão da etapa é julgada pela banca
/// da etapa dedicada à 1ª instância, depois pela da fase e, sem nenhuma delas, pelas bancas que avaliaram o item. A etapa decidiu
/// quando declara o tipo de decisão ou tem banca que o avalia; com alvo em item de avaliação, só a que contém o alvo.
/// </summary>
internal sealed record RecursoNaFase(FaseDeclarada Fase, int Posicao, RecursoDeclarado Recurso, EtapasDoProcesso Etapas) : IRecursoNoLugar
{
    public string Onde => $"fase {Fase.Citacao}";

    public EtapaJulgada? Etapa => null;

    public IReadOnlyList<DecisaoRecorrida> DecisoesRecorridas(ProcedimentoDeRecursoDeclarado? procedimento) =>
        procedimento switch
        {
            null => [DaFase([])],
            { Alvo: null } => DecisoesDoTipo(procedimento.TipoDeDecisao),
            { Alvo: { Tipo: TipoDeAlvoDoProcedimentoDeRecurso.ItemDeAvaliacao } alvo } => DecisoesDoItem(alvo, procedimento.TipoDeDecisao),
            _ => [DaFase([])],
        };

    public bool Indeterminado(ProcedimentoDeRecursoDeclarado? procedimento) =>
        JulgadorasIndeterminadas.DoRecursoDaFase(Fase, Etapas, procedimento).Count > 0;

    public FieldError NasBancas(DomainError erro) =>
        CronogramaDoProcesso.NaFase(Posicao, FaseDeclarada.ListaDasBancasRequeridas, erro);

    public FieldError NaInstanciaSuperior(DomainError erro) =>
        CronogramaDoProcesso.NaFase(Posicao, $"{FaseDeclarada.CampoDaRegraDeRecurso}.{QuemJulgaORecurso.CampoDaInstanciaSuperior}", erro);

    public DomainError SemBanca(DecisaoRecorrida decisao, TipoMotivoDeDecisao? tipoDeDecisao) =>
        decisao.EtapaQueDecidiu is { } etapa && tipoDeDecisao is { } tipo
            ? RecusasDoRecurso.SemBancaParaADecisaoDaEtapa(Fase.Citacao, etapa.Posicao, tipo)
            : RecusasDoRecurso.SemBancaNaFase(Fase.Citacao, tipoDeDecisao);

    private QuemJulgaORecurso.BancasDoNivel DedicadasDaFase =>
        new(QuemJulgaORecurso.Nivel.BancaDeRecursosDaFase, QuemJulgaORecurso.DedicadasDaPrimeiraInstancia(Fase.Bancas.Declaradas));

    // A fase também decide quando tem banca que avalia o tipo. Quando nenhuma etapa o decidiu, a decisão é dela, com ou sem banca.
    private DecisaoRecorrida[] DecisoesDoTipo(TipoMotivoDeDecisao tipoDeDecisao)
    {
        IReadOnlyList<BancaDeclarada> avaliadorasDaFase = QuemJulgaORecurso.QueAvaliaram(Fase.Bancas.Declaradas, tipoDeDecisao);
        DecisaoRecorrida[] dasEtapas = [.. EtapasOnde(etapa => etapa.AconteceNa(Fase) && Decidiu(etapa, tipoDeDecisao)).Select(etapa => DaEtapa(etapa, tipoDeDecisao, avaliadorasDaFase))];

        return avaliadorasDaFase.Count > 0 || dasEtapas.Length == 0 ? [DaFase(avaliadorasDaFase), .. dasEtapas] : dasEtapas;
    }

    private DecisaoRecorrida[] DecisoesDoItem(AlvoDoProcedimentoDeRecurso alvo, TipoMotivoDeDecisao tipoDeDecisao)
    {
        DecisaoRecorrida[] dasEtapas = [.. EtapasOnde(etapa => etapa.ContemOAlvo(alvo)).Select(etapa => DaEtapa(etapa, tipoDeDecisao, []))];

        return dasEtapas.Length > 0 ? dasEtapas : [DaFase([])];
    }

    private DecisaoRecorrida DaFase(IReadOnlyList<BancaDeclarada> avaliadoras) => new(null, [DedicadasDaFase], avaliadoras);

    // A etapa que declara o tipo sem ter banca que o avalie foi avaliada pelas bancas da fase.
    private DecisaoRecorrida DaEtapa(EtapaJulgada julgada, TipoMotivoDeDecisao tipoDeDecisao, IReadOnlyList<BancaDeclarada> avaliadorasDaFase)
    {
        IReadOnlyList<BancaDeclarada> bancasDaEtapa = julgada.Etapa.Bancas.Declaradas;
        IReadOnlyList<BancaDeclarada> proprias = QuemJulgaORecurso.QueAvaliaram(bancasDaEtapa, tipoDeDecisao);

        return new(
            julgada,
            [new(QuemJulgaORecurso.Nivel.BancaDeRecursosDaEtapa, QuemJulgaORecurso.DedicadasDaPrimeiraInstancia(bancasDaEtapa)), DedicadasDaFase],
            proprias.Count > 0 ? proprias : avaliadorasDaFase);
    }

    private IEnumerable<EtapaJulgada> EtapasOnde(Func<EtapaDeclarada, bool> condicao) =>
        Etapas.Etapas.Select(static (etapa, posicao) => new EtapaJulgada(etapa, posicao)).Where(julgada => condicao(julgada.Etapa));

    private static bool Decidiu(EtapaDeclarada etapa, TipoMotivoDeDecisao tipoDeDecisao) =>
        etapa.Atos.TiposDeDecisao.Contains(tipoDeDecisao)
        || etapa.Bancas.Declaradas.Any(banca => banca.Tipo.AvaliaODecisao(tipoDeDecisao));
}
