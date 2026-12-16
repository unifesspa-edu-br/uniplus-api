namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Contratos;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// As fases e as etapas declaradas com defeito em cada campo que a conferência localiza, para os assuntos lerem o conjunto como
/// ele chegou: cada declaração recusada leva a causa ao campo dela, e o conjunto recusa a repetição, a ausência e o vínculo.
/// </summary>
internal static class DeclaracoesComDefeitoParaOEsquema
{
    private const TipoDeBanca Banca = TipoDeBanca.AnaliseDocumental;

    internal static ContextoDaConferencia ContextoComTodosOsDefeitos()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();

        CronogramaDoProcesso cronograma = new(Fases());
        EtapasDoProcesso etapas = new(Etapas());
        ConfiguracaoDeclarada original = processo.Declaracao();
        ConfiguracaoDeclarada configuracao = new(original.Identidade, Cronograma(original.Cronograma, cronograma), Avaliacao(original.Avaliacao, etapas),
            original.Vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa);
        return new ContextoDaConferencia(configuracao, CadastrosDeTeste.Para(processo), cronograma, etapas);
    }

    private static CronogramaDeclarado Cronograma(CronogramaDeclarado original, CronogramaDoProcesso cronograma) =>
        new(original.Localidade, original.AlgoritmoContagemPrazo, original.CronogramaFases)
        {
            ConferenciasDasBancas = new(original.CronogramaFases.SelectMany(static fase => fase.BancasRequeridas).Select(static banca => banca.Chave)
                .Concat(cronograma.Fases.SelectMany(static fase => fase.Bancas.Declaradas).Select(static banca => banca.Chave))
                .Distinct().Select(static chave => new ConferenciaDaBancaDeclarada(chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.CreateVersion7())], []))),
        };

    private static AvaliacaoDeclarada Avaliacao(AvaliacaoDeclarada original, EtapasDoProcesso etapas) =>
        new(original.Etapas, original.CriteriosDesempate, original.Classificacao)
        {
            ConferenciasDasBancas = new(original.Etapas.SelectMany(static etapa => etapa.Bancas).Select(static banca => banca.Chave)
                .Concat(etapas.Etapas.SelectMany(static etapa => etapa.Bancas.Declaradas).Select(static banca => banca.Chave))
                .Distinct().Select(static chave => new ConferenciaDaBancaDeclarada(chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.CreateVersion7())], []))),
        };

    private static FaseDeclarada[] Fases()
    {
        Guid origemRepetida = Guid.CreateVersion7();
        ModeloDeFase invertida = new ModeloDeFase("A", 1) { OrigemId = origemRepetida, ComUnidade = false, AgrupaEtapas = true }
            .Janela(5, 1).Publicando(ModeloDeFase.Preliminar("X"), ModeloDeFase.Preliminar("X"));

        return
        [
            (invertida with { Bancas = [BancaDeFase("R", "R"), BancaDeFase()] }).Declarar(),
            new ModeloDeFase("A", 1) { OrigemId = origemRepetida, ColetaInscricao = true }.Declarar(),
            new ModeloDeFase("I", 3) { ColetaSolicitacaoIsencao = true, Bancas = [BancaDeFase(), BancaDeFase()] }.Declarar(),
        ];
    }

    private static BancaRequerida BancaDeFase(params string[] categorias) => BancaRequerida.Criar(ChaveLocal.Criar("banca").Value,
        TiposDeBancaCopiadosDeTeste.De(Banca), [.. categorias.Select(static c => CategoriaJulgada.Criar(Guid.CreateVersion7(), c, c))]);

    private static EtapaDeclarada[] Etapas()
    {
        Guid repetido = Guid.CreateVersion7();
        DateTimeOffset inicio = ModeloDeFase.Abertura;

        return
        [
            (new ModeloDeEtapa(string.Empty) { Id = repetido, Ordem = 1, Peso = null, NotaMaxima = null, Forma = null }).Declarar(),
            (new ModeloDeEtapa("Prova") { Id = repetido, Ordem = 1, FaseCodigo = "FASE_QUE_NAO_EXISTE", Inicio = inicio.AddDays(2), Fim = inicio }).Declarar(),
            (new ModeloDeEtapa("Prova do ENEM") { Ordem = 2 }.DoEnem() with { Peso = null, Bancas = [BancasDeTeste.DeRecursosDaEtapa()] }).Declarar(),
            new ModeloDeEtapa("Outra do ENEM") { Ordem = 3 }.DoEnem().Declarar(),
            (new ModeloDeEtapa("ENEM com conceito") { Ordem = 4 }.DoEnem() with { Conceito = ModeloDeEtapa.AptoInapto() }).Declarar(),
            (new ModeloDeEtapa("Escala fora do passo") { Ordem = 5 } with { NotaMinima = 11m, NotaMaxima = 10m, Passo = 0m }).Declarar(),
            (new ModeloDeEtapa("Eliminatória com peso") { Ordem = 6 }.SemNota() with { Peso = 1m }).Declarar(),
        ];
    }
}
