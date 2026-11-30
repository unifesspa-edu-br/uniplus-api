namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A apresentação do campo no formulário de inscrição (Rotulo/TipoDeCampo/
/// Obrigatorio) na factory de <see cref="DadoColetado"/>. A coerência entre TipoDeCampo e o
/// Dominio do dado no catálogo é validada na Application (cross-módulo) — coberta em
/// <c>DefinirDadosColetadosCommandHandlerTests</c>, não aqui.
/// </summary>
public sealed class DadoColetadoTests
{
    private static readonly CopiaDoItemNoCatalogo CopiaPadrao = ProtecaoDoDadoDeTeste.Copia();

    private static ApresentacaoDoCampo Campo(string rotulo, TipoDeCampo tipo, string? ajuda = null) => new(rotulo, tipo, ajuda);

    private static RegrasDoCampo Regras(Obrigatoriedade? obrigatoriedade = null, IReadOnlyList<RestricaoValor>? restricoes = null) =>
        new(null, obrigatoriedade ?? Obrigatoriedade.Nunca, restricoes ?? []);

    [Fact]
    public void Criar_CodigosComEspacos_GravaComoVieram()
    {
        Result<DadoColetado> resultado = DadoColetado.Criar(
            " DADO ", 0, " PAGINA ", Campo("Campo", TipoDeCampo.SimOuNao), Regras(), CopiaPadrao);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().NotBeNull();
        DadoColetado gravado = resultado.Value!;
        gravado.DadoCodigo.Should().Be(" DADO ");
        gravado.PaginaCodigo.Should().Be(" PAGINA ");
    }

    [Fact(DisplayName = "Rótulo vazio é recusado")]
    public void Criar_RotuloVazio_RetornaFalha()
    {
        Result<DadoColetado> resultado = DadoColetado.Criar(
            "COR_RACA", 0, null, Campo("", TipoDeCampo.EscolhaUnica), Regras(), CopiaPadrao);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(ItemFormularioErrorCodes.RotuloObrigatorio);
    }

    [Theory(DisplayName = "Classificação de proteção de dados fora do vocabulário fechado é recusada")]
    [InlineData("")]
    [InlineData("SEGREDO")]
    [InlineData("pessoal")]
    public void Criar_ClassificacaoProtecaoForaDoVocabulario_RetornaFalha(string classificacao)
    {
        Result<DadoColetado> resultado = DadoColetado.Criar(
            "COR_RACA", 0, null, Campo("Cor ou raça", TipoDeCampo.EscolhaUnica), Regras(), ProtecaoDoDadoDeTeste.Copia(classificacao));

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DadoColetadoErrorCodes.ClassificacaoProtecaoInvalida);
    }

    [Fact(DisplayName = "Rótulo só de espaço é recusado")]
    public void Criar_RotuloSoEspaco_RetornaFalha()
    {
        Result<DadoColetado> resultado = DadoColetado.Criar(
            "COR_RACA", 0, null, Campo("   ", TipoDeCampo.EscolhaUnica), Regras(), CopiaPadrao);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(ItemFormularioErrorCodes.RotuloObrigatorio);
    }

    [Theory(DisplayName = "O formato existe se, e só se, o campo é de texto")]
    [InlineData(TipoDeCampo.Texto, null, false)]
    [InlineData(TipoDeCampo.Texto, "CPF", true)]
    [InlineData(TipoDeCampo.SimOuNao, "CPF", false)]
    [InlineData(TipoDeCampo.SimOuNao, null, true)]
    public void Criar_FormatoSoEmCampoDeTexto(TipoDeCampo tipo, string? formato, bool aceito)
    {
        Result<DadoColetado> resultado = DadoColetado.Criar(
            "NOME_SOCIAL", 0, null, Campo("Nome social", tipo), Regras(), ProtecaoDoDadoDeTeste.Copia(formato: formato));

        if (aceito)
        {
            resultado.Value!.Formato.Should().Be(formato);
        }
        else
        {
            resultado.Error!.Code.Should().Be(ItemFormularioErrorCodes.FormatoIncoerente);
        }
    }

    [Fact(DisplayName = "Obrigatoriedade que cita o próprio dado é recusada")]
    public void Criar_ObrigatoriedadeAutorreferente_Recusa()
    {
        Obrigatoriedade quando = Obrigatoriedade.Quando(PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("PCD", Operador.Igual, System.Text.Json.JsonSerializer.SerializeToElement(true)).Value!)]).Value!);

        DadoColetado.Criar("PCD", 0, null, Campo("Pessoa com deficiência", TipoDeCampo.SimOuNao), Regras(quando), CopiaPadrao)
            .Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ItemFormularioErrorCodes.RegraAutorreferente);
    }

    [Theory(DisplayName = "O componente de exibição copiado do catálogo é do vocabulário fechado; sem declaração, é nulo")]
    [InlineData("MOEDA", true)]
    [InlineData("SITUACAO", true)]
    [InlineData(null, true)]
    [InlineData("REAIS", false)]
    [InlineData(" MOEDA", false)]
    [InlineData("MOEDA ", false)]
    [InlineData("moeda", false)]
    public void Criar_ComponenteDeExibicao_SoDoVocabularioFechado(string? componente, bool aceito)
    {
        CopiaDoItemNoCatalogo copia = ProtecaoDoDadoDeTeste.Copia(componenteExibicao: componente);
        Result<DadoColetado> resultado = DadoColetado.Criar("RENDA_BRUTA_FAMILIAR", 0, null, Campo("Renda bruta familiar", TipoDeCampo.Numero), Regras(), copia);

        resultado.IsSuccess.Should().Be(aceito);
        if (aceito)
        {
            (resultado.Value!.Descricao, resultado.Value.ComponenteExibicao).Should().Be((ProtecaoDoDadoDeTeste.Descricao, componente));
        }
        else
        {
            resultado.Error!.Code.Should().Be(DadoColetadoErrorCodes.ComponenteExibicaoInvalido);
        }
    }

    [Fact(DisplayName = "Ajuda acima do limite é recusada no campo")]
    public void Criar_AjudaLonga_Recusa() =>
        DadoColetado.Criar("PCD", 0, null, Campo("PCD", TipoDeCampo.SimOuNao, new string('a', FormaDoItem.AjudaMaxLength + 1)), Regras(), CopiaPadrao)
            .Errors.Should().ContainSingle().Which.Field.Should().Be("apresentacao.ajuda");

    public static TheoryData<TipoDeCampo, RestricaoValor, bool> RestricoesPorTipoDeCampo => new()
    {
        { TipoDeCampo.Numero, new FaixaNumerica(0, 10), true },
        { TipoDeCampo.Texto, new FaixaNumerica(0, 10), false },
        { TipoDeCampo.Texto, new TamanhoTexto(1, 10), true },
        { TipoDeCampo.Numero, new TamanhoTexto(1, 10), false },
        { TipoDeCampo.EscolhaMultipla, new OpcoesDasRespostas(["OPCAO_CURSO_1"]), true },
        { TipoDeCampo.SimOuNao, new OpcoesPermitidas([new OpcoesCondicionadas(null, ["SIM"])]), false },
    };

    [Theory(DisplayName = "A restrição cabe no tipo do campo: faixa no numérico, tamanho no de texto, opções no de seleção")]
    [MemberData(nameof(RestricoesPorTipoDeCampo))]
    public void Criar_RestricaoPorTipoDeCampo(TipoDeCampo tipo, RestricaoValor restricao, bool aceita)
    {
        string? formato = tipo == TipoDeCampo.Texto ? "LIVRE" : null;
        Result<DadoColetado> resultado = DadoColetado.Criar(
            "CAMPO", 0, null, Campo("Campo", tipo), Regras(restricoes: [restricao]), ProtecaoDoDadoDeTeste.Copia(formato: formato));

        if (aceita)
        {
            resultado.Value!.Restricoes.Should().Equal(restricao);
        }
        else
        {
            resultado.Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(
                new { Field = "regras.restricoes[0]", Error = new { Code = ItemFormularioErrorCodes.RestricaoIncoerente } });
        }
    }

    [Fact(DisplayName = "Duas restrições do mesmo tipo no item são recusadas")]
    public void Criar_RestricaoRepetida_Recusa() =>
        DadoColetado.Criar(
                "IDADE", 0, null, Campo("Idade", TipoDeCampo.Numero), Regras(restricoes: [new FaixaNumerica(0, null), new FaixaNumerica(null, 100)]), CopiaPadrao)
            .Errors.Should().ContainSingle().Which.Error.Code.Should().Be(RestricaoValorErrorCodes.TipoRepetido);

    [Theory(DisplayName = "Limite da faixa com mais casas decimais do que o edital congela é recusado")]
    [InlineData("0.0001", true)]
    [InlineData("0.00001", false)]
    public void Criar_LimiteDaFaixaAlemDasCasasDecimais(string minimo, bool aceita) =>
        DadoColetado.Criar(
                "NOTA",
                0,
                null,
                Campo("Nota", TipoDeCampo.Numero),
                Regras(restricoes: [new FaixaNumerica(decimal.Parse(minimo, System.Globalization.CultureInfo.InvariantCulture), null)]),
                CopiaPadrao)
            .IsSuccess.Should().Be(aceita);

    [Fact(DisplayName = "As opções permitidas entram nas condições do item como pertinência do próprio dado, para os vínculos de valor")]
    public void Condicoes_OpcoesPermitidas_CitamOsValoresDoProprioDado()
    {
        DadoColetado dado = DadoColetado.Criar(
            "COR_RACA",
            1,
            null,
            Campo("Cor ou raça", TipoDeCampo.EscolhaUnica),
            Regras(restricoes: [new OpcoesPermitidas([new OpcoesCondicionadas(null, ["PRETA", "PARDA"])])]),
            CopiaPadrao).Value!;

        CondicaoDnf pertinencia = dado.Condicoes.Should().ContainSingle().Which;
        pertinencia.Dado.Should().Be("COR_RACA");
        pertinencia.Valor.EnumerateArray().Select(static v => v.GetString()).Should().Equal("PARDA", "PRETA");
    }

    [Fact(DisplayName = "As condições do item reúnem a exibição, a obrigatoriedade, o impedimento e as opções")]
    public void Condicoes_TodasAsRegras_ReunemAsCondicoesDeCadaUma()
    {
        PredicadoDnf Citando(string dado) => PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar(dado, Operador.Igual, System.Text.Json.JsonSerializer.SerializeToElement(true)).Value!)]).Value!;
        RegrasDoCampo regras = new(
            Citando("ANTERIOR_EXIBICAO"),
            Obrigatoriedade.Quando(Citando("ANTERIOR_OBRIGATORIEDADE")),
            [new OpcoesPermitidas([new OpcoesCondicionadas(Citando("ANTERIOR_OPCOES"), ["PRETA"])])],
            new Impedimento(Citando("COR_RACA"), "Quem responde assim não pode se inscrever."));

        DadoColetado dado = DadoColetado.Criar("COR_RACA", 1, null, Campo("Cor ou raça", TipoDeCampo.EscolhaUnica), regras, CopiaPadrao).Value!;

        dado.Condicoes.Select(static c => c.Dado).Should().BeEquivalentTo(
            ["ANTERIOR_EXIBICAO", "ANTERIOR_OBRIGATORIEDADE", "COR_RACA", "ANTERIOR_OPCOES", "COR_RACA"]);
    }

    [Fact(DisplayName = "Rótulo com espaços nas bordas é aparado")]
    public void Criar_RotuloComEspacos_EAparado()
    {
        Result<DadoColetado> resultado = DadoColetado.Criar(
            "COR_RACA", 0, null, Campo("  Cor ou raça  ", TipoDeCampo.EscolhaUnica), Regras(), CopiaPadrao);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Rotulo.Should().Be("Cor ou raça");
    }

    [Fact(DisplayName = "Dado válido com apresentação completa é aceito")]
    public void Criar_ApresentacaoCompleta_Aceita()
    {
        Result<DadoColetado> resultado = DadoColetado.Criar(
            "BAIXA_RENDA", 0, null, Campo("Baixa renda", TipoDeCampo.SimOuNao), Regras(Obrigatoriedade.Sempre), CopiaPadrao);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Rotulo.Should().Be("Baixa renda");
        resultado.Value!.TipoDeCampo.Should().Be(TipoDeCampo.SimOuNao);
        resultado.Value!.Obrigatoriedade.Should().Be(Obrigatoriedade.Sempre);
    }

    [Fact(DisplayName = "Código do dado acima do limite é recusado")]
    public void Criar_DadoCodigoMuitoLongo_Recusa()
    {
        string codigoLongo = new('A', FormaDoItem.DadoCodigoMaxLength + 1);

        Result<DadoColetado> resultado = DadoColetado.Criar(
            codigoLongo, 0, null, Campo("Rótulo", TipoDeCampo.EscolhaUnica), Regras(), CopiaPadrao);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(ItemFormularioErrorCodes.DadoCodigoTamanho);
    }

    [Fact(DisplayName = "Rótulo acima do limite é recusado")]
    public void Criar_RotuloMuitoLongo_Recusa()
    {
        string rotuloLongo = new('a', FormaDoItem.RotuloMaxLength + 1);

        Result<DadoColetado> resultado = DadoColetado.Criar(
            "COR_RACA", 0, null, Campo(rotuloLongo, TipoDeCampo.EscolhaUnica), Regras(), CopiaPadrao);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(ItemFormularioErrorCodes.RotuloTamanho);
    }

    [Fact(DisplayName = "ADR-0125: violações independentes acumulam num único lote")]
    public void Criar_OrdemNegativaERotuloVazio_AcumulaAsDuasViolacoes()
    {
        Result<DadoColetado> resultado = DadoColetado.Criar(
            "COR_RACA", -1, null, Campo("", TipoDeCampo.EscolhaUnica), Regras(), CopiaPadrao);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => e.Error.Code).Should().BeEquivalentTo(
        [
            ItemFormularioErrorCodes.OrdemInvalida,
            ItemFormularioErrorCodes.RotuloObrigatorio,
        ]);
    }

    [Fact]
    public void ConferirForma_RestricaoRecusadaNaLeitura_NaoAcusaMunicipioSemUfEConfereOResto()
    {
        RegrasLidasDoCampo regras = new(null, Obrigatoriedade.Nunca, [null], null);

        List<FieldError> erros = DadoColetado.ConferirForma("MUNICIPIO_FICTICIO", -1, ApresentacaoLidaDoCampo.De(Campo("Município", TipoDeCampo.Municipio)), regras, CopiaPadrao);

        erros.Select(static e => e.Error.Code).Should().Equal(ItemFormularioErrorCodes.OrdemInvalida);
    }

    [Fact]
    public void ConferirForma_RestricaoLidaForaDoTipoEOutraRecusada_AcusaSoAQueFoiLida()
    {
        RegrasLidasDoCampo regras = new(null, Obrigatoriedade.Nunca, [null, new FaixaNumerica(1, 2)], null);

        List<FieldError> erros = DadoColetado.ConferirForma("TEXTO_FICTICIO", 0, ApresentacaoLidaDoCampo.De(Campo("Texto", TipoDeCampo.Texto)), regras, CopiaPadrao with { Formato = "LIVRE" });

        erros.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("regras.restricoes[1]", ItemFormularioErrorCodes.RestricaoIncoerente));
    }

    [Fact]
    public void ConferirForma_ObrigatoriedadeRecusadaNaLeitura_ConfereAFormaSemAcusarAObrigatoriedade()
    {
        RegrasLidasDoCampo regras = new(null, null, [], null);

        List<FieldError> erros = DadoColetado.ConferirForma("DADO_FICTICIO", 0, ApresentacaoLidaDoCampo.De(Campo("", TipoDeCampo.SimOuNao)), regras, CopiaPadrao);

        erros.Select(static e => e.Error.Code).Should().Equal(ItemFormularioErrorCodes.RotuloObrigatorio);
    }

    [Fact]
    public void ConferirForma_RegrasLidasPorInteiro_DaOMesmoResultadoDaCriacao()
    {
        RegrasDoCampo regras = Regras(restricoes: [new FaixaNumerica(1, 2)]);

        List<FieldError> erros = DadoColetado.ConferirForma("DADO_FICTICIO", 0, ApresentacaoLidaDoCampo.De(Campo("Campo", TipoDeCampo.SimOuNao)), RegrasLidasDoCampo.De(regras), CopiaPadrao);
        Result<DadoColetado> criacao = DadoColetado.Criar("DADO_FICTICIO", 0, null, Campo("Campo", TipoDeCampo.SimOuNao), regras, CopiaPadrao);

        erros.Select(static e => e.Error.Code).Should().Equal(criacao.Errors.Select(static e => e.Error.Code));
        erros.Should().ContainSingle();
    }

    [Fact]
    public void ConferirForma_TipoDeCampoNaoLido_ConfereOrdemEClassificacaoENaoOFormatoNemARestricao()
    {
        RegrasLidasDoCampo regras = new(null, Obrigatoriedade.Nunca, [new FaixaNumerica(1, 2)], null);
        CopiaDoItemNoCatalogo copia = CopiaPadrao with { Formato = "FORMATO_QUALQUER", ClassificacaoProtecao = "CLASSIFICACAO_FORA" };

        List<FieldError> erros = DadoColetado.ConferirForma("DADO_FICTICIO", -1, new ApresentacaoLidaDoCampo("Campo", null, null), regras, copia);

        erros.Select(static e => e.Error.Code).Should().Equal(ItemFormularioErrorCodes.OrdemInvalida, DadoColetadoErrorCodes.ClassificacaoProtecaoInvalida);
    }
}
