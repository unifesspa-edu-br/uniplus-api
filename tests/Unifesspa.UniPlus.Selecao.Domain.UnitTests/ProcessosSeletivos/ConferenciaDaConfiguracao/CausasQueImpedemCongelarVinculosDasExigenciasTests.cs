namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ConferenciaDaConfiguracao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

public sealed class CausasQueImpedemCongelarVinculosDasExigenciasTests
{
    private readonly FaseCronograma _fase = FaseDaRetificacaoDeTeste.Fase(1, "PROVA");
    private readonly EtapaProcesso _etapa = FaseDaRetificacaoDeTeste.EtapaComPeso(Guid.CreateVersion7(), "Prova", 1m, "PROVA");

    [Fact]
    public void Conferir_FaseAusente_RecusaNoCampoDaFase() =>
        Causas([Documento("a", Guid.CreateVersion7(), null)], [_etapa]).Should().Equal(
            ("DocumentoExigido.FaseNaoPertenceAoProcesso", "exigencias[0].momento.faseId"));

    [Fact]
    public void Conferir_EtapaAusente_RecusaNoCampoDaEtapa() =>
        Causas([Documento("a", _fase.Id, Guid.CreateVersion7())], [_etapa]).Should().Equal(
            ("DocumentoExigido.EtapaNaoPertenceAoProcesso", "exigencias[0].momento.etapaId"));

    [Fact]
    public void Conferir_EtapaDeOutraFase_RecusaNoCampoDaEtapa()
    {
        EtapaProcesso etapa = FaseDaRetificacaoDeTeste.EtapaComPeso(Guid.CreateVersion7(), "Analise", 1m, "ANALISE");
        Causas([Documento("a", _fase.Id, etapa.Id)], [etapa]).Should().Equal(
            ("DocumentoExigido.EtapaNaoPertenceAFase", "exigencias[0].momento.etapaId"));
    }

    [Fact]
    public void Conferir_VinculosCoerentes_NaoRecusa() =>
        Causas([Documento("a", _fase.Id, _etapa.Id)], [_etapa]).Should().BeEmpty();

    [Fact]
    public void Conferir_SegundaExigenciaComFaseAusente_ApontaSegundaPosicao() =>
        Causas([Documento("a", _fase.Id, null), Documento("b", Guid.CreateVersion7(), null)], [_etapa]).Should().Equal(
            ("DocumentoExigido.FaseNaoPertenceAoProcesso", "exigencias[1].momento.faseId"));

    private (string Code, string? Field)[] Causas(DocumentoExigido[] documentos, EtapaProcesso[] etapas)
    {
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        ConfiguracaoDeclarada configuracao = new(original.Identidade, new CronogramaDeclarado(null, null, [_fase]),
            new AvaliacaoDeclarada(etapas, original.Avaliacao.CriteriosDesempate, original.Avaliacao.Classificacao), original.Vagas,
            new ExigenciasDeclaradas(documentos, []), original.Coleta, original.DivulgacaoETaxa);
        ContextoDaConferencia contexto = ContextoDaConferencia.De(configuracao, CadastrosDeTeste.Para(ProcessoConformeFactory.Criar()));
        return [.. CausasQueImpedemCongelar.Assuntos.Single(a => a.Nome == NomeDoAssunto.Conjunto).Causas(contexto)
            .Where(c => c.Error.Code.StartsWith("DocumentoExigido.", StringComparison.Ordinal)).Select(c => (c.Error.Code, c.Field))];
    }

    private static DocumentoExigido Documento(string chave, Guid fase, Guid? etapa) => DocumentoExigido.Criar(ChaveLocal.Criar(chave).Value,
        new DocumentoExigidoDeclarado(
            new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "DOC", "Documento", "GERAL", ProtecaoDoDocumentoDeTeste.Pessoal),
            new MomentoDaExigencia(fase, etapa, FormularioDeTeste.FormularioDaInscricao),
            new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []), new IndeferimentoDoDocumento(false, null, []),
            new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, null, null), null)).Value!;
}
