namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class OrigemDasPublicacoesDaRetificacaoTests
{
    [Theory(DisplayName = "A recusa numa publicação aponta a posição enviada, e não a oficial")]
    [InlineData("fases[0].produtos[0].atoCodigo", "/cronograma/fases/0/publicacoesPrevistas/1/atoCodigo")]
    [InlineData("fases[0].produtos[1].papel", "/cronograma/fases/0/publicacoesPrevistas/0/papel")]
    [InlineData("etapas[0].produtos[0].atoCodigo", "/etapas/0/publicacoesPrevistas/1/atoCodigo")]
    [InlineData("etapas[0].produtos[1].papel", "/etapas/0/publicacoesPrevistas/0/papel")]
    public void Das_PublicacoesEmOutraOrdem_TraduzPeloAtoEPapel(string campo, string ponteiro)
    {
        ConfiguracaoDeclarada configuracao = Configuracao();
        OrigemNoDocumento origem = OrigemDasPublicacoesDaRetificacao.Das(Documento(Preliminar(0, AtoDoResultado), Definitivo(1, AtoDoDefinitivo)), configuracao);
        PonteiroNoDocumento.Converter(campo, origem).Should().Be(ponteiro);
    }

    [Fact(DisplayName = "A publicação que o documento não traz é apontada pela lista")]
    public void Das_PublicacaoAusenteNoDocumento_ApontaALista()
    {
        OrigemNoDocumento origem = OrigemDasPublicacoesDaRetificacao.Das(Documento(Preliminar(0, AtoDoResultado)), Configuracao());
        PonteiroNoDocumento.Converter("fases[0].produtos[0].atoCodigo", origem).Should().Be("/cronograma/fases/0/publicacoesPrevistas");
        PonteiroNoDocumento.Converter("fases[0].produtos[1].atoCodigo", origem).Should().Be("/cronograma/fases/0/publicacoesPrevistas/0/atoCodigo");
    }

    [Fact(DisplayName = "A lista que a leitura das inclusões já guarda não se repete")]
    public void Das_ListaJaLida_NaoRepete()
    {
        OrigemNoDocumento dasInclusoes = OrigemNoDocumento.DasPosicoes(new Dictionary<string, IReadOnlyList<int>> { ["fases[0].produtos"] = [1, 0] });
        OrigemNoDocumento origem = OrigemDasPublicacoesDaRetificacao.Das(Documento(Preliminar(0, AtoDoResultado)), Configuracao(), dasInclusoes);
        origem.TemLista("fases[0].produtos").Should().BeFalse();
        origem.TemLista("etapas[0].produtos").Should().BeTrue();
    }

    private static ConfiguracaoDeclarada Configuracao() =>
        ConfiguracaoLidaDeTeste.LerConfiguracao(Documento(Definitivo(0, AtoDoDefinitivo), Preliminar(1, AtoDoResultado))).Configuracao;

    private static DeclaracoesDoDocumento Documento(params ProdutoNoDocumento[] produtos)
    {
        DeclaracoesDoDocumento documento = ConfiguracaoLidaDeTeste.DocumentoComMotivos();
        return documento with
        {
            Fases = [documento.Fases[0].Publicando(produtos), documento.Fases[1]],
            Etapas = [documento.Etapas[0] with { PublicacoesPrevistas = produtos }],
        };
    }
}
