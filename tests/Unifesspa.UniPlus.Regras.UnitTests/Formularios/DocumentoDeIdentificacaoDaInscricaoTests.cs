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
    [InlineData("RG", true, false, false, false)]
    [InlineData("CIN", false, false, false, true)]
    [InlineData("CNH", false, true, false, false)]
    [InlineData("CARTEIRA_DE_TRABALHO", false, true, false, false)]
    [InlineData("CARTEIRA_CONSELHO_PROFISSIONAL", false, true, false, false)]
    [InlineData("PASSAPORTE", false, false, true, false)]
    [InlineData("IDENTIDADE_FUNCIONAL", false, true, false, false)]
    [InlineData("IDENTIDADE_MILITAR", false, true, false, false)]
    public void Avaliar_DocumentoEscolhido_ExibeSomenteNumerosAplicaveis(string documento, bool rg, bool numero, bool passaporte, bool cin)
    {
        AvaliacaoFormulario avaliacao = Avaliar(("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", documento));
        Visivel(avaliacao, "RG_NUMERO").Should().Be(rg);
        Visivel(avaliacao, "DOCUMENTO_IDENTIFICACAO_NUMERO").Should().Be(numero);
        Visivel(avaliacao, "PASSAPORTE_NUMERO").Should().Be(passaporte);
        Visivel(avaliacao, "CIN_VALIDADE_INDETERMINADA").Should().Be(cin);
        Visivel(avaliacao, "DOCUMENTO_IDENTIFICACAO_DATA_EMISSAO").Should().Be(documento != "RG");
        Visivel(avaliacao, "DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR").Should().Be(documento == "IDENTIDADE_FUNCIONAL");
        Visivel(avaliacao, "DOCUMENTO_IDENTIFICACAO_UF").Should().Be(documento is not ("RG" or "PASSAPORTE"));
    }

    [Theory]
    [InlineData("CIN")]
    [InlineData("CNH")]
    [InlineData("PASSAPORTE")]
    [InlineData("CARTEIRA_DE_TRABALHO")]
    [InlineData("CARTEIRA_CONSELHO_PROFISSIONAL")]
    [InlineData("IDENTIDADE_MILITAR")]
    public void Avaliar_OrgaoDoDocumento_UsaDadoDoCatalogoSomenteParaODocumento(string documento)
    {
        string codigo = $"{documento}_ORGAO_EMISSOR";
        DadoColetadoInput item = ConjuntoBasicoDaInscricao.Itens.Single(i => i.DadoCodigo == codigo);
        item.Apresentacao!.TipoDeCampo.Should().Be(TipoDeCampo.EscolhaUnica.Codigo());
        item.Regras!.Restricoes.Should().BeNullOrEmpty();
        foreach (string escolhido in new[] { "RG", "CIN", "CNH", "PASSAPORTE", "CARTEIRA_DE_TRABALHO", "CARTEIRA_CONSELHO_PROFISSIONAL", "IDENTIDADE_FUNCIONAL", "IDENTIDADE_MILITAR" })
        {
            AvaliacaoFormulario avaliacao = Avaliar(("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", escolhido));
            Visivel(avaliacao, codigo).Should().Be(escolhido == documento);
        }
    }

    [Theory]
    [InlineData("CIN")]
    [InlineData("CNH")]
    [InlineData("PASSAPORTE")]
    [InlineData("CARTEIRA_DE_TRABALHO")]
    [InlineData("CARTEIRA_CONSELHO_PROFISSIONAL")]
    [InlineData("IDENTIDADE_MILITAR")]
    public void Avaliar_OrgaoOutro_ExigeNomeSomenteParaOutro(string documento)
    {
        string codigo = $"{documento}_ORGAO_EMISSOR";
        AvaliacaoFormulario outro = Avaliar(("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", documento), (codigo, "OUTRO"));
        AvaliacaoFormulario conhecido = Avaliar(("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", documento), (codigo, "EXEMPLO"), ("DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR", "Nome antigo"));
        outro.Itens.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR").Obrigatorio.Should().Be(Ternario.Verdadeiro);
        Visivel(outro, "DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR").Should().BeTrue();
        Visivel(conhecido, "DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR").Should().BeFalse();
        conhecido.Dados["DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR"].Estado.Should().Be(EstadoDado.NaoAplicavel);
    }

    [Fact]
    public void Avaliar_IdentidadeFuncional_ExigeSomenteNomeDoOrgao()
    {
        AvaliacaoFormulario avaliacao = Avaliar(("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", "IDENTIDADE_FUNCIONAL"));
        avaliacao.Itens.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR").Obrigatorio.Should().Be(Ternario.Verdadeiro);
        Visivel(avaliacao, "DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR").Should().BeTrue();
        ConjuntoBasicoDaInscricao.Itens.Should().NotContain(static i => i.DadoCodigo == "IDENTIDADE_FUNCIONAL_ORGAO_EMISSOR");
        DadoColetadoInput nome = ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR");
        DadoColetadoInput nomeRg = ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "RG_ORGAO_EMISSOR_OUTRO");
        nome.Apresentacao!.Rotulo.Should().Be("Nome do órgão emissor");
        nome.Regras!.Restricoes.Should().BeEquivalentTo(nomeRg.Regras!.Restricoes);
    }

    [Fact]
    public void Avaliar_TrocaDeIdentidadeMilitarParaCnh_DesconsideraOrgaoAnterior()
    {
        AvaliacaoFormulario avaliacao = Avaliar(("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", "CNH"), ("IDENTIDADE_MILITAR_ORGAO_EMISSOR", "EB"), ("CNH_ORGAO_EMISSOR", "DETRAN"));
        avaliacao.Dados["IDENTIDADE_MILITAR_ORGAO_EMISSOR"].Estado.Should().Be(EstadoDado.NaoAplicavel);
        avaliacao.Itens.Single(static i => i.DadoCodigo == "IDENTIDADE_MILITAR_ORGAO_EMISSOR").Obrigatorio.Should().Be(Ternario.Falso);
        Visivel(avaliacao, "CNH_ORGAO_EMISSOR").Should().BeTrue();
        Visivel(avaliacao, "DOCUMENTO_IDENTIFICACAO_ORGAO_EMISSOR").Should().BeFalse();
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
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Avaliar_Cin_ExigeDataSomenteQuandoDeterminada(bool indeterminada, bool exibe)
    {
        AvaliacaoFormulario avaliacao = Avaliar(("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", "CIN"), ("CIN_VALIDADE_INDETERMINADA", indeterminada));
        Visivel(avaliacao, "CIN_DATA_VALIDADE").Should().Be(exibe);
        ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "CIN_VALIDADE_INDETERMINADA").Apresentacao!.Ajuda.Should().BeNull();
    }

    [Fact]
    public void Referencia_RgGravadoAntesDoSeletor_AtualizaCondicoes()
    {
        DadoColetadoInput[] antigos = ItensLegados();
        IReadOnlyList<DadoColetadoInput> referencia = ConjuntoBasicoDaInscricao.Referencia(antigos);
        AvaliacaoFormulario avaliacao = AvaliarItens(referencia, ("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", "CNH"));
        avaliacao.Itens.Where(static i => i.DadoCodigo.StartsWith("RG_", StringComparison.Ordinal))
            .Should().OnlyContain(static i => i.Visivel == Ternario.Falso && i.Obrigatorio == Ternario.Falso);
        ConferirRegrasDoRg(referencia, antigos);
    }

    [Fact]
    public void Referencia_PassaporteGravadoAntesDoSeletor_ExigeNumeroParaBrasileiro()
    {
        IReadOnlyList<DadoColetadoInput> referencia = ConjuntoBasicoDaInscricao.Referencia(ItensLegados());
        AvaliacaoFormulario avaliacao = AvaliarItens(referencia, ("NACIONALIDADE", "NATO"), ("DOCUMENTO_IDENTIFICACAO", "PASSAPORTE"));
        avaliacao.Itens.Single(static i => i.DadoCodigo == "PASSAPORTE_NUMERO").Visivel.Should().Be(Ternario.Verdadeiro);
        avaliacao.Itens.Single(static i => i.DadoCodigo == "PASSAPORTE_NUMERO").Obrigatorio.Should().Be(Ternario.Verdadeiro);
    }

    [Fact]
    public void MesclarItens_OpcoesDoDocumento_PreservaRestricao()
    {
        DadoColetadoInput documento = ItemComOpcoesBuilder.Criar("DOCUMENTO_IDENTIFICACAO", "RG", "CIN");
        (IReadOnlyList<DadoColetadoInput> itens, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens([documento], [], ConjuntoBasicoDaInscricao.Itens);
        erros.Should().BeEmpty();
        itens.Single(static i => i.DadoCodigo == "DOCUMENTO_IDENTIFICACAO").Regras!.Restricoes.Should().BeEquivalentTo(documento.Regras!.Restricoes);
    }

    [Fact]
    public void MesclarItens_OpcoesDeOutroItemBasico_Recusa()
    {
        (_, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens([ItemComOpcoesBuilder.Criar("COR_RACA", "BRANCA")], [], ConjuntoBasicoDaInscricao.Itens);
        erros.Should().ContainSingle();
    }

    private static DadoColetadoInput[] ItensLegados() => [.. ConjuntoBasicoDaInscricao.Itens
        .Where(static i => i.DadoCodigo != "DOCUMENTO_IDENTIFICACAO")
        .Select(static i => i.DadoCodigo.StartsWith("RG_", StringComparison.Ordinal) || i.DadoCodigo == "PASSAPORTE_NUMERO"
            ? i with { Regras = i.Regras! with { Exibicao = CondicaoLegada(i.DadoCodigo) } } : i)];

    private static void ConferirRegrasDoRg(IReadOnlyList<DadoColetadoInput> referencia, DadoColetadoInput[] antigos)
    {
        foreach (DadoColetadoInput item in referencia.Where(static i => i.DadoCodigo.StartsWith("RG_", StringComparison.Ordinal)))
        {
            DadoColetadoInput canonico = ConjuntoBasicoDaInscricao.Itens.Single(i => i.DadoCodigo == item.DadoCodigo);
            item.Regras!.Exibicao.Should().BeEquivalentTo(canonico.Regras!.Exibicao);
            item.Regras.Obrigatoriedade.Should().BeEquivalentTo(canonico.Regras.Obrigatoriedade);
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
                new HashSet<string>(StringComparer.Ordinal), new Dictionary<string, DadoResolvido>(StringComparer.Ordinal), Envio: null));

    private static DefinicaoItem DefinicaoDoItem(DadoColetadoInput item)
    {
        RegrasDoCampoInput regras = item.Regras!;
        return new DefinicaoItem(item.DadoCodigo, EntradaDeRegras.Predicado(regras.Exibicao).Value,
            EntradaDeRegras.Obrigatoriedade(regras.Obrigatoriedade!.Tipo, null)!,
            [.. (regras.Restricoes ?? []).Select(static r => EntradaDeRegras.Restricao(r).Value!)]);
    }
}
