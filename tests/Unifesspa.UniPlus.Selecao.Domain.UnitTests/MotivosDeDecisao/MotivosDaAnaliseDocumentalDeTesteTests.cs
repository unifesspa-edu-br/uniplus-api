namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.MotivosDeDecisao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class MotivosDaAnaliseDocumentalDeTesteTests
{
    [Fact]
    public void Escolha_SemBancaDocumental_NaoAcrescentaMotivo()
    {
        ProcessoSeletivo processo = ProcessoParaMotivos.Rascunho();
        ProcessoParaMotivos.DeclararNaFase(processo, "INSCRICAO", TipoMotivoDeDecisao.AnaliseDocumental);
        ProcessoParaMotivos.DeclararNaEtapa(processo, "Prova objetiva", TipoMotivoDeDecisao.AnaliseDocumental);
        MotivosDaAnaliseDocumentalDeTeste.Escolha(processo).Should().BeEmpty();
        MotivosDeDecisaoDoProcessoDeTeste.Escolha(processo)
            .Should().NotContain(m => m.Escolhido.Tipo == TipoMotivoDeDecisao.AnaliseDocumental);
    }

    [Fact]
    public void Escolha_FaseEEtapaComBancaETipo_EscolheEmCadaLugar()
    {
        ProcessoSeletivo processo = ProcessoParaMotivos.SemFasesNemEtapas();
        FaseCronograma fase = Fase();
        EtapaProcesso etapa = Etapa();
        processo.DefinirCronogramaFases([fase], [], new([])).IsSuccess.Should().BeTrue();
        processo.DefinirEtapas([etapa], new([])).IsSuccess.Should().BeTrue();
        MotivosDaAnaliseDocumentalDeTeste.Escolha(processo).Should().HaveCount(3);
    }
    [Fact]
    public void EscolhaDoProcesso_FaseEEtapaComBancaDocumental_IncluiMotivosDosDoisLugares()
    {
        ProcessoSeletivo processo = ProcessoParaMotivos.SemFasesNemEtapas();
        processo.DefinirCronogramaFases([Fase()], [], new([])).IsSuccess.Should().BeTrue();
        processo.DefinirEtapas([Etapa()], new([])).IsSuccess.Should().BeTrue();
        MotivosDeDecisaoDoProcessoDeTeste.Escolha(processo)
            .Where(m => m.Escolhido.Tipo == TipoMotivoDeDecisao.AnaliseDocumental)
            .Should().HaveCount(3).And.OnlyContain(m => m.Escolhido.Sentido == SentidoDoMotivo.Desfavoravel);
    }

    private static FaseCronograma Fase() => new ModeloDeFase("HABILITACAO", 1)
    {
        Bancas = [BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental)],
        TiposDeDecisao = ["ANALISE_DOCUMENTAL"],
    }.Criar();

    private static EtapaProcesso Etapa() => new ModeloDeEtapa("Documentos")
    {
        Bancas = [BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDocumental)],
        TiposDeDecisao = ["ANALISE_DOCUMENTAL"],
    }.Criar();
}
