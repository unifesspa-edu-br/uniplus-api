namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.MotivosDeDecisao;

/// <summary>A vigência da escolha de um motivo no edital: de que versão entra e até que versão vale.</summary>
public sealed class MotivoDeDecisaoDoProcessoTests
{
    private static MotivoDeDecisaoDoProcesso Escolha(int versaoDeEntrada)
    {
        ProcessoSeletivo processo = ProcessoParaMotivos.Rascunho();

        return ProcessoParaMotivos.Escolha(
            processo,
            ProcessoParaMotivos.LugarDaFase(processo, "INSCRICAO"),
            ProcessoParaMotivos.Motivo(TipoMotivoDeDecisao.Classificacao, "NOTA_ZERADA", SentidoDoMotivo.Desfavoravel),
            versaoDeEntrada);
    }

    [Theory(DisplayName = "Só o motivo da análise documental marcado como falta de envio é do sistema")]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental, "SEM_ENVIO", true)]
    [InlineData(TipoMotivoDeDecisao.AnaliseDocumental, null, false)]
    [InlineData(TipoMotivoDeDecisao.Classificacao, null, false)]
    [InlineData(TipoMotivoDeDecisao.IsencaoDaTaxa, "CADASTRO_UNICO", false)]
    public void EhDaFaltaDeEnvio_SoNaAnaliseDocumentalMarcada(TipoMotivoDeDecisao tipo, string? subclassificacao, bool esperado)
    {
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(
            new CamposDoMotivo(tipo.Codigo(), "MOTIVO", "Motivo", subclassificacao, SentidoDoMotivo.Desfavoravel)).Value!;
        LugarDaDecisao lugar = LugarDaDecisao.DaFase(Guid.CreateVersion7());

        MotivoDeDecisaoDoProcesso.Copiar(Guid.CreateVersion7(), lugar, origem, 1, justificativa: null).EhDaFaltaDeEnvio.Should().Be(esperado);
    }

    [Theory(DisplayName = "A escolha é pendente na versão em que entra e nas anteriores a ela, e deixa de ser na seguinte")]
    [InlineData(2, 2, true)]
    [InlineData(2, 1, true)]
    [InlineData(2, 3, false)]
    [InlineData(1, 1, true)]
    public void PendenteNa_Bordas(int entrada, int versaoEmPreparo, bool pendente) =>
        Escolha(entrada).PendenteNa(versaoEmPreparo).Should().Be(pendente);

    [Fact(DisplayName = "No rascunho, com a versão 1 em preparo, a escolha que entra na versão 1 é pendente")]
    public void PendenteNa_NoRascunho() =>
        Escolha(VersaoConfiguracao.NumeroDaAbertura).PendenteNa(VersaoConfiguracao.NumeroDaAbertura).Should().BeTrue();

    [Theory(DisplayName = "A escolha sem saída vale da versão de entrada em diante")]
    [InlineData(3, 2, false)]
    [InlineData(3, 3, true)]
    [InlineData(3, 4, true)]
    public void ValeNaVersao_SemSaida(int entrada, int versao, bool vale) =>
        MotivoDeDecisaoDoProcesso.ValeNaVersao(versao).Compile()(Escolha(entrada)).Should().Be(vale);

    [Fact(DisplayName = "A vigência não nasce com a versão de entrada anterior à primeira")]
    public void Vigencia_EntradaAbaixoDaPrimeira_Recusa()
    {
        FluentActions.Invoking(() => Escolha(0)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void SairNaVersao_VersaoPosterior_PreservaHistorico()
    {
        MotivoDeDecisaoDoProcesso escolha = Escolha(2);
        escolha.SairNaVersao(3);
        escolha.Vigencia.VersaoDoEditalDeSaida.Should().Be(3);
        MotivoDeDecisaoDoProcesso.ValeNaVersao(2).Compile()(escolha).Should().BeTrue();
        MotivoDeDecisaoDoProcesso.ValeNaVersao(3).Compile()(escolha).Should().BeFalse();
        FluentActions.Invoking(() => escolha.SairNaVersao(4)).Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void SairNaVersao_NaoPosteriorAEntrada_Recusa(int saida)
    {
        MotivoDeDecisaoDoProcesso escolha = Escolha(2);
        FluentActions.Invoking(() => escolha.SairNaVersao(saida)).Should().Throw<ArgumentOutOfRangeException>();
        escolha.Vigencia.VersaoDoEditalDeSaida.Should().BeNull();
    }

    [Fact(DisplayName = "A escolha levada ao processo que nasce é outra linha, ligada a esse processo, com o mesmo conteúdo")]
    public void ParaOProcesso_CopiaALinhaLigadaAoProcesso()
    {
        MotivoDeDecisaoDoProcesso escolha = Escolha(VersaoConfiguracao.NumeroDaAbertura);
        Guid processo = Guid.CreateVersion7();

        MotivoDeDecisaoDoProcesso levada = escolha.ParaOProcesso(processo);

        levada.Should().NotBeSameAs(escolha);
        levada.Id.Should().NotBe(escolha.Id);
        levada.ProcessoSeletivoId.Should().Be(processo);
        levada.Should().BeEquivalentTo(escolha, opcoes => opcoes.Excluding(m => m.Id).Excluding(m => m.ProcessoSeletivoId));
    }
}
