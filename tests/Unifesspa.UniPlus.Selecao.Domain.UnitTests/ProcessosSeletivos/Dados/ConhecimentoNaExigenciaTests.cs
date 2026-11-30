namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

/// <summary>
/// O dado no formulário que entrega a exigência de documento: conhecido pela ordem do cronograma, com a marca "no mesmo momento da
/// anterior", e não pela vez do envio. A isenção antes da inscrição, sem a marca, cita dado que só se conhece depois dela.
/// </summary>
public sealed class ConhecimentoNaExigenciaTests
{
    private const string OrigemEscolar = "origem_escolar";

    private readonly FaseCronograma _isencao = FaseDeTeste.Criar(1, "ISENCAO", coletaSolicitacaoIsencao: true);

    private static CatalogoDosDadosCitados Catalogo(Dictionary<string, string> fases, Dictionary<string, IReadOnlyCollection<string>>? derivados = null) =>
        new(fases, [], derivados ?? []);

    private static FaseCronograma Inscricao(bool marcada) => FaseDeTeste.Criar(2, "INSCRICAO", coletaInscricao: true, noMesmoMomentoDaAnterior: marcada);

    private ConhecimentoNaExigencia Conhecer(
        FaseCronograma inscricao, CatalogoDosDadosCitados catalogo, string dado = OrigemEscolar, params string[] dadosDaInscricao)
    {
        FormularioDeclarado formularioDaInscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", inscricao);
        FormularioDeclarado pedido = ColetaDeTeste.Facultativo("PEDIDO", _isencao);
        ConhecimentoDosDados conhecimento = new(
            [ColetaDeTeste.Coleta(formularioDaInscricao, dadosDaInscricao.Length == 0 ? [OrigemEscolar] : dadosDaInscricao), ColetaDeTeste.Coleta(pedido, "renda")],
            catalogo,
            [_isencao, inscricao]);

        return conhecimento.NaExigencia(dado, new PontoDeUso(_isencao, pedido));
    }

    [Fact(DisplayName = "O dado da inscrição, na exigência da isenção que vem antes dela, sem a marca, é recusado como resolvido em fase posterior")]
    public void DadoDaInscricao_NaIsencaoAntesDela_SemMarca_Recusa()
    {
        ConhecimentoNaExigencia conhecimento = Conhecer(Inscricao(marcada: false), Catalogo(new() { [OrigemEscolar] = "INSCRICAO" }));

        conhecimento.Conhecido.Should().BeFalse();
        conhecimento.RecusaDaFase.Should().NotBeNull();
        conhecimento.RecusaDaFase!.Code.Should().Be(DocumentoExigidoErrorCodes.DadoResolvidoEmFasePosterior);
        conhecimento.RecusaDaFase.Message.Should().Contain("'Inscrição'").And.NotContain("INSCRICAO").And.Contain("(ordem 2)").And.Contain("(ordem 1)");
    }

    [Fact(DisplayName = "Com a marca na inscrição, a isenção e a inscrição acontecem juntas e o dado é conhecido")]
    public void DadoDaInscricao_NaIsencaoNoMesmoMomento_ComMarca_EConhecido()
    {
        ConhecimentoNaExigencia conhecimento = Conhecer(Inscricao(marcada: true), Catalogo(new() { [OrigemEscolar] = "INSCRICAO" }));

        conhecimento.Conhecido.Should().BeTrue();
        conhecimento.RecusaDaFase.Should().BeNull();
    }

    [Fact(DisplayName = "A fase do catálogo que o cronograma não tem é recusada com a recusa do ponto de resolução")]
    public void FaseDoCatalogoForaDoCronograma_Recusa()
    {
        ConhecimentoNaExigencia conhecimento = Conhecer(Inscricao(marcada: false), Catalogo(new() { [OrigemEscolar] = "FASE_QUE_NAO_EXISTE" }));

        conhecimento.RecusaDaFase!.Code.Should().Be(DocumentoExigidoErrorCodes.PontoResolucaoForaDoCronograma);
        conhecimento.Conhecido.Should().BeFalse();
    }

    [Fact(DisplayName = "O derivado vale pela fase da dependência mais tardia: sem a marca é posterior, com a marca é conhecido")]
    public void Derivado_ValePelaFaseDaDependencia()
    {
        CatalogoDosDadosCitados catalogo = Catalogo(new() { ["idade"] = "ISENCAO" }, new() { ["idade"] = ["data_de_nascimento"] });

        Conhecer(Inscricao(marcada: false), catalogo, "idade", "data_de_nascimento").RecusaDaFase!.Code
            .Should().Be(DocumentoExigidoErrorCodes.DadoResolvidoEmFasePosterior);
        Conhecer(Inscricao(marcada: true), catalogo, "idade", "data_de_nascimento").Conhecido.Should().BeTrue();
    }

    [Fact(DisplayName = "O derivado com dependência que ninguém produz não é conhecido, e sem recusa de fase")]
    public void DerivadoComDependenciaDesconhecida_NaoEConhecido()
    {
        CatalogoDosDadosCitados catalogo = Catalogo([], new() { ["idade"] = ["dado_que_ninguem_produz"] });

        ConhecimentoNaExigencia conhecimento = Conhecer(Inscricao(marcada: true), catalogo, "idade");

        conhecimento.Situacao.Should().Be(ConhecimentoDoDadoNoPonto.DependenciaDesconhecida);
        conhecimento.RecusaDaFase.Should().BeNull();
        conhecimento.Conhecido.Should().BeFalse();
    }

    [Fact(DisplayName = "O dado de formulário que a exigência não alcança fica com a situação da origem, sem julgar a fase")]
    public void RespostaNaoAlcancada_SemJulgarAFase()
    {
        FaseCronograma inscricao = Inscricao(marcada: false);
        FormularioDeclarado pedidoDaInscricao = ColetaDeTeste.Facultativo("PEDIDO_INSCRICAO", inscricao);
        FormularioDeclarado pedido = ColetaDeTeste.Facultativo("PEDIDO", _isencao);
        ConhecimentoDosDados conhecimento = new(
            [ColetaDeTeste.Coleta(pedidoDaInscricao, OrigemEscolar), ColetaDeTeste.Coleta(pedido, "renda")],
            Catalogo(new() { [OrigemEscolar] = "INSCRICAO" }),
            [_isencao, inscricao]);

        ConhecimentoNaExigencia resultado = conhecimento.NaExigencia(OrigemEscolar, new PontoDeUso(_isencao, pedido));

        resultado.Situacao.Should().Be(ConhecimentoDoDadoNoPonto.RespostaNaoAlcancada);
        resultado.RecusaDaFase.Should().BeNull();
    }

    [Fact(DisplayName = "O dado sem origem no processo fica fora do processo, sem julgar a fase")]
    public void DadoSemOrigem_ForaDoProcesso()
    {
        ConhecimentoNaExigencia resultado = Conhecer(Inscricao(marcada: false), Catalogo([]), "dado_desconhecido");

        resultado.Situacao.Should().Be(ConhecimentoDoDadoNoPonto.ForaDoProcesso);
        resultado.RecusaDaFase.Should().BeNull();
    }

    [Fact(DisplayName = "Sem o dado ou sem o ponto, a pergunta não se faz")]
    public void SemDadoOuPonto_Lanca()
    {
        ConhecimentoDosDados conhecimento = new([], Catalogo([]), [_isencao]);

        Func<ConhecimentoNaExigencia> semDado = () => conhecimento.NaExigencia(" ", new PontoDeUso(_isencao, null));
        Func<ConhecimentoNaExigencia> semPonto = () => conhecimento.NaExigencia("dado", null!);

        semDado.Should().Throw<ArgumentException>();
        semPonto.Should().Throw<ArgumentNullException>();
    }
}
