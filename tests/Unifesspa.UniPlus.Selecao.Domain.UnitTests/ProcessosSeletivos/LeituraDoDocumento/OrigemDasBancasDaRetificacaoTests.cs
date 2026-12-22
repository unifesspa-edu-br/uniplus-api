namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class OrigemDasBancasDaRetificacaoTests
{
    [Fact]
    public void Das_BancasMantidasReordenadas_TraduzAsPosicoesDaFaseEDaEtapa()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        DeclaracoesDoDocumento enviado = original with
        {
            Fases = [original.Fases[0] with { Bancas = [original.Fases[0].Bancas[0] with { PosicaoNoDocumento = 3 }] }, original.Fases[1]],
            Etapas = [original.Etapas[0] with { Bancas = [original.Etapas[0].Bancas[0] with { PosicaoNoDocumento = 2 }] }],
        };
        BancasMantidasLidas mantidas = BancasMantidasNaRetificacao.Ler(enviado, configuracao, Alteracoes());
        OrigemNoDocumento origem = OrigemDasBancasDaRetificacao.Das(enviado, configuracao, null, mantidas);
        PonteiroNoDocumento.Converter("fases[0].bancasRequeridas[0]", origem).Should().Be("/cronograma/fases/0/bancasRequeridas/3");
        PonteiroNoDocumento.Converter("etapas[0].bancas[0]", origem).Should().Be("/etapas/0/bancas/2");
    }

    [Fact]
    public void Das_RegraMantidaInvalida_PreservaRecusaDaLeitura()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        BancaNoDocumento invalida = original.Fases[0].Bancas[0] with { PosicaoNoDocumento = 2, RegraDeDeliberacao = Votacao() with { Suplentes = -1 } };
        DeclaracoesDoDocumento enviado = original with { Fases = [original.Fases[0] with { Bancas = [invalida] }, original.Fases[1]] };
        BancasMantidasLidas mantidas = BancasMantidasNaRetificacao.Ler(enviado, configuracao, Alteracoes());
        OrigemNoDocumento origem = OrigemDasBancasDaRetificacao.Das(enviado, configuracao, null, mantidas);
        origem.PartesRecusadas.Should().ContainSingle().Which.Causa.Field.Should().Be("/cronograma/fases/0/bancasRequeridas/2/regraDeDeliberacao/suplentes");
    }

    [Fact]
    public void Das_ItensDeBancasMantidas_TraduzAsPosicoesDaFaseEDaEtapa()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        DeclaracoesDoDocumento enviado = original with
        {
            Fases = [original.Fases[0] with { Bancas = [original.Fases[0].Bancas[0] with { PosicaoNoDocumento = 3 }] }, original.Fases[1]],
            Etapas = [original.Etapas[0] with { Bancas = [original.Etapas[0].Bancas[0] with { PosicaoNoDocumento = 2 }] }],
        };
        AlteracoesDoDocumento alteracoes = new([
            new("/cronograma/fases", "inscricao", "bancasRequeridas/fase/itensDeConferencia", "/exemplo", TipoDaAlteracao.CampoAlterado),
            new("/etapas", "prova_objetiva", "bancas/etapa/itensDeConferencia", "/exemplo", TipoDaAlteracao.CampoAlterado)]);
        BancasMantidasLidas mantidas = BancasMantidasNaRetificacao.Ler(enviado, configuracao, alteracoes);
        OrigemNoDocumento origem = OrigemDasBancasDaRetificacao.Das(enviado, configuracao, null, mantidas);
        PonteiroNoDocumento.Converter("fases[0].bancasRequeridas[0]", origem).Should().Be("/cronograma/fases/0/bancasRequeridas/3");
        PonteiroNoDocumento.Converter("etapas[0].bancas[0]", origem).Should().Be("/etapas/0/bancas/2");
    }

    [Fact(DisplayName = "Bancas que não mudaram também têm a posição enviada")]
    public void Das_NenhumaBancaMudou_TraduzAsPosicoesDaFaseEDaEtapa()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        DeclaracoesDoDocumento enviado = ComBancasNasPosicoes(original, naFase: 1, naEtapa: 4);

        OrigemNoDocumento origem = OrigemDasBancasDaRetificacao.Das(enviado, configuracao, null, null);

        PonteiroNoDocumento.Converter("fases[0].bancasRequeridas[0]", origem).Should().Be("/cronograma/fases/0/bancasRequeridas/1");
        PonteiroNoDocumento.Converter("etapas[0].bancas[0]", origem).Should().Be("/etapas/0/bancas/4");
    }

    [Fact(DisplayName = "A fase e a etapa que o documento não traz ficam sem posição, e a lista já lida nas inclusões não se repete")]
    public void Das_ParteAusenteOuJaLida_NaoRepeteALista()
    {
        DeclaracoesDoDocumento original = DocumentoComBancas();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        OrigemNoDocumento dasInclusoes = OrigemNoDocumento.DasPosicoes(new Dictionary<string, IReadOnlyList<int>> { ["fases[0].bancasRequeridas"] = [7] });

        OrigemNoDocumento origem = OrigemDasBancasDaRetificacao.Das(original with { Etapas = [] }, configuracao, null, null, dasInclusoes);

        origem.TemLista("fases[0].bancasRequeridas").Should().BeFalse();
        origem.TemLista("etapas[0].bancas").Should().BeFalse();
    }

    private static DeclaracoesDoDocumento ComBancasNasPosicoes(DeclaracoesDoDocumento original, int naFase, int naEtapa) => original with
    {
        Fases = [original.Fases[0] with { Bancas = [original.Fases[0].Bancas[0] with { PosicaoNoDocumento = naFase }] }, original.Fases[1]],
        Etapas = [original.Etapas[0] with { Bancas = [original.Etapas[0].Bancas[0] with { PosicaoNoDocumento = naEtapa }] }],
    };

    private static DeclaracoesDoDocumento DocumentoComBancas()
    {
        DeclaracoesDoDocumento documento = ConfiguracaoLidaDeTeste.DocumentoComMotivos();
        return documento with
        {
            Fases = [documento.Fases[0] with { Bancas = [Banca(0, "fase", "ANALISE_RECURSOS", [], Votacao())] }, documento.Fases[1]],
            Etapas = [documento.Etapas[0] with { Bancas = [Banca(0, "etapa", "ANALISE_RECURSOS", [], Votacao())] }]
        };
    }

    private static AlteracoesDoDocumento Alteracoes() => new([
        new("/cronograma/fases", "inscricao", "bancasRequeridas/fase/regraDeDeliberacao", "/exemplo", TipoDaAlteracao.CampoAlterado),
        new("/etapas", "prova_objetiva", "bancas/etapa/regraDeDeliberacao", "/exemplo", TipoDaAlteracao.CampoAlterado)]);

    private static DeclaracaoDaDeliberacao Votacao() => new("COLEGIADA_COM_VOTACAO", 3, 1,
        new(2, "MAIORIA_ABSOLUTA", "VOTO_DA_PRESIDENCIA", "PRESIDENCIA_NO_QUORUM", null));
}
