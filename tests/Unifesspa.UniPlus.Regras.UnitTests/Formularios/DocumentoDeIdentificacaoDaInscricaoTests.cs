namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public class DocumentoDeIdentificacaoDaInscricaoTests : TestesDeAvaliacao
{
    [Theory]
    [InlineData("RG", true, false)]
    [InlineData("CIN", false, true)]
    public void Avaliar_DocumentoEscolhido_ExibeCamposAplicaveis(string documento, bool rg, bool cin)
    {
        AvaliacaoFormulario avaliacao = Avaliar(("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", documento));
        Visivel(avaliacao, "RG_NUMERO").Should().Be(rg);
        Visivel(avaliacao, "CIN_ORGAO_EMISSOR").Should().Be(cin);
        Visivel(avaliacao, "DOCUMENTO_IDENTIFICACAO_UF").Should().Be(cin);
        Visivel(avaliacao, "DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO").Should().Be(cin);
        Visivel(avaliacao, "PASSAPORTE_NUMERO").Should().BeFalse();
    }

    [Fact]
    public void Avaliar_Brasileiro_OfereceSomenteRgECin()
    {
        DadoColetadoInput item = ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO");
        item.Regras!.Restricoes!.Should().ContainSingle().Which.Entradas!.Single().Valores.Should().Equal("RG", "CIN");
        Avaliar(("NACIONALIDADE", "NATO")).Itens.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO")
            .Opcoes!.Codigos.Should().BeEquivalentTo("RG", "CIN");
    }

    [Fact]
    public void Dados_DocumentosNaoOferecidos_NaoIncluiCamposExclusivos()
    {
        string[] removidos = ["DOCUMENTO_IDENTIFICACAO_NUMERO", "CNH_ORGAO_EMISSOR", "PASSAPORTE_ORGAO_EMISSOR",
            "CARTEIRA_DE_TRABALHO_ORGAO_EMISSOR", "CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR", "IDENTIDADE_MILITAR_ORGAO_EMISSOR"];
        ConjuntoBasicoDaInscricao.Dados.Should().NotIntersectWith(removidos);
    }

    [Fact]
    public void Avaliar_OrgaoOutro_ExigeNomeSomenteParaOutro()
    {
        AvaliacaoFormulario outro = Avaliar(("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", "CIN"), ("CIN_ORGAO_EMISSOR", "OUTRO"));
        AvaliacaoFormulario conhecido = Avaliar(("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", "CIN"), ("CIN_ORGAO_EMISSOR", "SSP"));
        outro.Itens.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR").Obrigatorio.Should().Be(Ternario.Verdadeiro);
        Visivel(outro, "DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR").Should().BeTrue();
        Visivel(conhecido, "DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR").Should().BeFalse();
    }

    [Fact]
    public void Avaliar_TrocaDeRgParaCin_DesconsideraDadosDoRg()
    {
        AvaliacaoFormulario avaliacao = Avaliar(("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", "CIN"), ("RG_NUMERO", "EXEMPLO"));
        avaliacao.Dados["RG_NUMERO"].Estado.Should().Be(EstadoDado.NaoAplicavel);
        avaliacao.Itens.Single(static i => i.DadoCodigo == "RG_NUMERO").Obrigatorio.Should().Be(Ternario.Falso);
    }

    [Fact]
    public void Avaliar_Estrangeiro_PreservaPassaporteERnm()
    {
        AvaliacaoFormulario avaliacao = Avaliar(("NACIONALIDADE", "ESTRANGEIRO"));
        Visivel(avaliacao, "DOCUMENTO_IDENTIFICACAO").Should().BeFalse();
        Visivel(avaliacao, "PASSAPORTE_NUMERO").Should().BeTrue();
        Visivel(avaliacao, "RNM_NUMERO").Should().BeTrue();
    }

    [Theory]
    [InlineData("CIN", 59, false, false, true)]
    [InlineData("CIN", 60, false, true, false)]
    [InlineData("CIN", 60, true, true, true)]
    [InlineData("RG", 60, true, false, false)]
    public void Avaliar_IdadeEDocumento_ExigeValidadeQuandoAplicavel(
        string documento, int idade, bool resposta, bool perguntaVisivel, bool dataVisivel)
    {
        AvaliacaoFormulario avaliacao = Avaliar(("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", documento),
            ("IDADE_NA_DATA_DO_ENVIO", idade), ("CIN_TEM_DATA_DE_VALIDADE", resposta));
        Visivel(avaliacao, "CIN_TEM_DATA_DE_VALIDADE").Should().Be(perguntaVisivel);
        Visivel(avaliacao, "CIN_DATA_VALIDADE").Should().Be(dataVisivel);
        avaliacao.Itens.Single(static i => i.DadoCodigo == "CIN_DATA_VALIDADE").Obrigatorio
            .Should().Be(dataVisivel ? Ternario.Verdadeiro : Ternario.Falso);
    }

    [Fact]
    public void Avaliar_IdadeAusente_NaoExigeItensDaValidade()
    {
        AvaliacaoFormulario avaliacao = Avaliar(("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", "CIN"));
        Visivel(avaliacao, "CIN_TEM_DATA_DE_VALIDADE").Should().BeFalse();
        Visivel(avaliacao, "CIN_DATA_VALIDADE").Should().BeFalse();
        avaliacao.Itens.Where(static i => i.DadoCodigo is "CIN_TEM_DATA_DE_VALIDADE" or "CIN_DATA_VALIDADE")
            .Should().OnlyContain(static i => i.Obrigatorio != Ternario.Verdadeiro);
    }

    [Fact]
    public void Completar_RgGravadoAntesDoSeletor_AtualizaCondicoes()
    {
        DadoColetadoInput[] antigos = ItensLegados();
        IReadOnlyList<DadoColetadoInput> doConjunto = ConjuntoBasicoDaInscricao.CompletarComOConjuntoAtual(antigos, [], []).Itens;
        AvaliacaoFormulario avaliacao = AvaliarItens(doConjunto, ("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", "CIN"));
        avaliacao.Itens.Where(static i => i.DadoCodigo.StartsWith("RG_", StringComparison.Ordinal))
            .Should().OnlyContain(static i => i.Visivel == Ternario.Falso && i.Obrigatorio == Ternario.Falso);
        ConferirRegrasDoRg(doConjunto, antigos);
    }

    [Theory]
    [InlineData("NATO", false)]
    [InlineData("ESTRANGEIRO", true)]
    public void Completar_PassaporteGravadoAntesDoSeletor_SomenteParaEstrangeiro(string nacionalidade, bool visivel)
    {
        IReadOnlyList<DadoColetadoInput> doConjunto = ConjuntoBasicoDaInscricao.CompletarComOConjuntoAtual(ItensLegados(), [], []).Itens;
        AvaliacaoFormulario avaliacao = AvaliarItens(doConjunto, ("NACIONALIDADE", nacionalidade));
        Visivel(avaliacao, "PASSAPORTE_NUMERO").Should().Be(visivel);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MesclarItens_OpcoesDoDocumentoAlteradas_Recusa(bool todas)
    {
        DadoColetadoInput doConjunto = ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO");
        string[] valores = todas ? ["RG", "CIN", "CNH", "CARTEIRA_DE_TRABALHO", "CARTEIRA_CONSELHO_PROFISSIONAL", "PASSAPORTE", "IDENTIDADE_FUNCIONAL", "IDENTIDADE_MILITAR"] : ["RG"];
        DadoColetadoInput documento = doConjunto with { Regras = doConjunto.Regras! with { Restricoes = [new RestricaoValorInput("OPCOES_PERMITIDAS", Entradas: [new OpcoesCondicionadasInput(valores)])] } };
        (_, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens([documento], []);
        erros.Should().ContainSingle(e => e.Error.Code == "EstruturaFormulario.DadoBasicoAlterado");
    }

    [Fact]
    public void Completar_DocumentoGravadoSemRestricao_AtualizaEAceitaReenvio()
    {
        DadoColetadoInput doConjunto = ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO");
        DadoColetadoInput antigo = doConjunto with { Regras = doConjunto.Regras! with { Restricoes = null } };
        IReadOnlyList<DadoColetadoInput> completos = ConjuntoBasicoDaInscricao.CompletarComOConjuntoAtual([antigo], [], []).Itens;
        completos.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO").Regras.Should().BeEquivalentTo(doConjunto.Regras);
        (_, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens([doConjunto], []);
        erros.Should().BeEmpty();
    }

    [Fact]
    public void MesclarItens_OpcoesDeOutroItemBasico_Recusa()
    {
        (_, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens([ItemComOpcoesBuilder.Criar("COR_RACA", "BRANCA")], []);
        erros.Should().ContainSingle();
    }

    [Theory]
    [InlineData("DOCUMENTO_IDENTIFICACAO_NUMERO")]
    [InlineData("CNH_ORGAO_EMISSOR")]
    [InlineData("PASSAPORTE_ORGAO_EMISSOR")]
    [InlineData("CARTEIRA_DE_TRABALHO_ORGAO_EMISSOR")]
    [InlineData("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR")]
    [InlineData("IDENTIDADE_MILITAR_ORGAO_EMISSOR")]
    [InlineData("CIN_VALIDADE_INDETERMINADA")]
    public void MesclarItens_ItemLegadoNaSecaoReservada_MantemERecusa(string codigo)
    {
        DadoColetadoInput[] antigos = ItensLegados();
        IReadOnlyList<DadoColetadoInput> doConjunto = ConjuntoBasicoDaInscricao.CompletarComOConjuntoAtual(antigos, [], []).Itens;
        int indice = Array.FindIndex(antigos, i => i.DadoCodigo == codigo);
        doConjunto.Should().NotContain(i => i.DadoCodigo == codigo);
        (IReadOnlyList<DadoColetadoInput> itens, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens(antigos, []);
        itens.Should().ContainSingle(i => i.DadoCodigo == codigo);
        erros.Should().Contain(e => e.Field == $"itens[{indice}].paginaCodigo" && e.Error.Code == "EstruturaFormulario.SecaoReservada");
    }

    private static DadoColetadoInput[] ItensLegados() => [.. ConjuntoBasicoDaInscricao.Itens
        .Select(static i => i.DadoCodigo.StartsWith("RG_", StringComparison.Ordinal) || i.DadoCodigo == "PASSAPORTE_NUMERO"
            ? i with { Regras = i.Regras! with { Exibicao = CondicaoLegada(i.DadoCodigo) } } : i),
        new("DOCUMENTO_IDENTIFICACAO_NUMERO", 100, null, null, ConjuntoBasicoDaInscricao.CodigoDaSecao),
        new("CNH_ORGAO_EMISSOR", 101, null, null, ConjuntoBasicoDaInscricao.CodigoDaSecao),
        new("PASSAPORTE_ORGAO_EMISSOR", 102, null, null, ConjuntoBasicoDaInscricao.CodigoDaSecao),
        new("CARTEIRA_DE_TRABALHO_ORGAO_EMISSOR", 103, null, null, ConjuntoBasicoDaInscricao.CodigoDaSecao),
        new("CARTEIRA_CONSELHO_PROFISSIONAL_ORGAO_EMISSOR", 104, null, null, ConjuntoBasicoDaInscricao.CodigoDaSecao),
        new("IDENTIDADE_MILITAR_ORGAO_EMISSOR", 105, null, null, ConjuntoBasicoDaInscricao.CodigoDaSecao),
        new("CIN_VALIDADE_INDETERMINADA", 106, null, null, ConjuntoBasicoDaInscricao.CodigoDaSecao)];

    private static void ConferirRegrasDoRg(IReadOnlyList<DadoColetadoInput> completos, DadoColetadoInput[] antigos)
    {
        foreach (DadoColetadoInput item in completos.Where(static i => i.DadoCodigo.StartsWith("RG_", StringComparison.Ordinal)))
        {
            DadoColetadoInput doConjunto = ConjuntoBasicoDaInscricao.Itens.Single(i => i.DadoCodigo == item.DadoCodigo);
            item.Regras!.Exibicao.Should().BeEquivalentTo(doConjunto.Regras!.Exibicao);
            item.Regras.Obrigatoriedade.Should().BeEquivalentTo(doConjunto.Regras.Obrigatoriedade);
            item.Regras.Restricoes.Should().BeEquivalentTo(antigos.Single(i => i.DadoCodigo == item.DadoCodigo).Regras!.Restricoes);
        }
    }

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> CondicaoLegada(string codigo) =>
        codigo == "RG_ORGAO_EMISSOR_OUTRO"
            ? [[new CondicaoPrecondicaoInput("RG_ORGAO_EMISSOR", "IGUAL", JsonSerializer.SerializeToElement("OUTRO"))]]
            : codigo == "PASSAPORTE_NUMERO"
            ? [[new CondicaoPrecondicaoInput("NACIONALIDADE", "IGUAL", JsonSerializer.SerializeToElement("ESTRANGEIRO"))]]
            : [[new CondicaoPrecondicaoInput("NACIONALIDADE", "DIFERENTE", JsonSerializer.SerializeToElement("ESTRANGEIRO"))]];

    private static bool Visivel(AvaliacaoFormulario avaliacao, string codigo) =>
        avaliacao.Itens.Single(i => i.DadoCodigo == codigo).Visivel == Ternario.Verdadeiro;

    private AvaliacaoFormulario Avaliar(params (string Dado, object Valor)[] respostas) =>
        AvaliarItens(ConjuntoBasicoDaInscricao.Itens, respostas);

    private AvaliacaoFormulario AvaliarItens(IReadOnlyList<DadoColetadoInput> itens, params (string Dado, object Valor)[] respostas) =>
        AvaliarDefinicao(new DefinicaoFormulario([new DefinicaoPagina(ConjuntoBasicoDaInscricao.CodigoDaSecao, null,
            [.. itens.Select(DefinicaoDoItem)])], termos: [], derivacoes: []),
            new EntradaAvaliacaoFormulario(respostas.ToDictionary(static r => r.Dado, static r => JsonSerializer.SerializeToElement(r.Valor), StringComparer.Ordinal),
                new HashSet<string>(StringComparer.Ordinal), respostas.Where(static r => r.Dado == "IDADE_NA_DATA_DO_ENVIO")
                    .ToDictionary(static r => r.Dado, static r => DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(r.Valor)), StringComparer.Ordinal), Envio: null));

    private static DefinicaoItem DefinicaoDoItem(DadoColetadoInput item)
    {
        RegrasDoCampoInput regras = item.Regras!;
        return new DefinicaoItem(item.DadoCodigo, EntradaDeRegras.Predicado(regras.Exibicao).Value,
            EntradaDeRegras.Obrigatoriedade(regras.Obrigatoriedade!.Tipo, null)!,
            [.. (regras.Restricoes ?? []).Select(static r => EntradaDeRegras.Restricao(r).Value!)]);
    }
}
