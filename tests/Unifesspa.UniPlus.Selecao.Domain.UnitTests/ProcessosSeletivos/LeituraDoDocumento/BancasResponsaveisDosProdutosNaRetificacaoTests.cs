namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class BancasResponsaveisDosProdutosNaRetificacaoTests
{
    [Theory]
    [InlineData(false, "anterior", "nova")]
    [InlineData(false, null, "nova")]
    [InlineData(false, "anterior", null)]
    [InlineData(true, "anterior", "nova")]
    [InlineData(true, null, "nova")]
    [InlineData(true, "anterior", null)]
    public void Ler_BancaAlteradaEmProdutoExistente_DevolveValorEnviado(bool naEtapa, string? anterior, string? atual)
    {
        DeclaracoesDoDocumento original = DocumentoComProduto(naEtapa, anterior);
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        DeclaracoesDoDocumento enviado = DocumentoComProduto(naEtapa, atual);
        ParteRecusada[] recusas = configuracao.Origem.PartesRecusadas.ToArray();
        BancasResponsaveisDosProdutosLidas lidas = BancasResponsaveisDosProdutosNaRetificacao.Ler(enviado, configuracao, Alteracoes(naEtapa, 4));
        lidas.Itens.Should().ContainSingle().Which.Should().Be(new BancaResponsavelLidaDoProduto(
            naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase, Chave(naEtapa), AtoDoResultado, PapelDaPublicacaoPrevista.Preliminar, atual));
        configuracao.Origem.PartesRecusadas.Should().Equal(recusas);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ler_ProdutoIncluidoOuNaoEncontrado_Ignora(bool naEtapa)
    {
        DeclaracoesDoDocumento original = DocumentoComProduto(naEtapa, null);
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        DeclaracoesDoDocumento enviado = ComProduto(original, naEtapa, new(4, AtoDoDefinitivo, PapelDaPublicacaoPrevista.Definitivo, "nova"));
        BancasResponsaveisDosProdutosNaRetificacao.Ler(enviado, configuracao, Alteracoes(naEtapa, 4)).Itens.Should().BeEmpty();
        BancasResponsaveisDosProdutosNaRetificacao.Ler(original, configuracao, Alteracoes(naEtapa, 9)).Itens.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ler_LugarForaDoProcessoOuDocumento_Ignora(bool naEtapa)
    {
        DeclaracoesDoDocumento original = DocumentoComProduto(naEtapa, null);
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        AlteracoesDoDocumento ausente = new([new(Bloco(naEtapa), "ausente", "publicacoesPrevistas/4/bancaResponsavelChave", "/ponteiro", TipoDaAlteracao.CampoAlterado)]);
        DeclaracoesDoDocumento incluido = naEtapa
            ? original with { Etapas = [original.Etapas[0] with { Chave = "ausente" }] }
            : original with { Fases = [original.Fases[0] with { Chave = "ausente" }] };
        BancasResponsaveisDosProdutosNaRetificacao.Ler(incluido, configuracao, ausente).Itens.Should().BeEmpty();
        DeclaracoesDoDocumento semLugar = naEtapa ? original with { Etapas = [] } : original with { Fases = [] };
        BancasResponsaveisDosProdutosNaRetificacao.Ler(semLugar, configuracao, Alteracoes(naEtapa, 4)).Itens.Should().BeEmpty();
    }

    [Fact]
    public void Ler_SomenteAtoAlterado_NaoDevolveProduto()
    {
        DeclaracoesDoDocumento documento = DocumentoComProduto(false, "nova");
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(documento).Configuracao;
        AlteracoesDoDocumento alteracoes = new([new(Bloco(false), Chave(false), "publicacoesPrevistas/4/atoCodigo", "/ponteiro", TipoDaAlteracao.CampoAlterado)]);
        BancasResponsaveisDosProdutosNaRetificacao.Ler(documento, configuracao, alteracoes).Itens.Should().BeEmpty();
    }

    private static DeclaracoesDoDocumento DocumentoComProduto(bool naEtapa, string? banca) =>
        ComProduto(ConfiguracaoLidaDeTeste.DocumentoComMotivos(), naEtapa, new(4, AtoDoResultado, PapelDaPublicacaoPrevista.Preliminar, banca));

    private static DeclaracoesDoDocumento ComProduto(DeclaracoesDoDocumento documento, bool naEtapa, ProdutoNoDocumento produto) => naEtapa
        ? documento with { Etapas = [documento.Etapas[0] with { PublicacoesPrevistas = [produto] }] }
        : documento with { Fases = [documento.Fases[0].Publicando(produto), documento.Fases[1]] };

    private static AlteracoesDoDocumento Alteracoes(bool naEtapa, int posicao) =>
        new([new(Bloco(naEtapa), Chave(naEtapa), $"publicacoesPrevistas/{posicao}/bancaResponsavelChave", "/ponteiro", TipoDaAlteracao.CampoAlterado)]);

    private static string Bloco(bool naEtapa) => naEtapa ? "/etapas" : "/cronograma/fases";

    private static string Chave(bool naEtapa) => naEtapa ? "prova_objetiva" : "inscricao";
}
