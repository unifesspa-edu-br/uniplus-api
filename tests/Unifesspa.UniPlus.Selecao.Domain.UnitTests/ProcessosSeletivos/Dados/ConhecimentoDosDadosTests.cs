namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

/// <summary>
/// O dado é conhecido no ponto quando o produtor é o formulário do ponto ou um que ele alcança, a fase do
/// catálogo não é posterior ao momento do ponto e o derivado tem todas as dependências conhecidas
/// (UNI-REQ-0144, UNI-REQ-0077). O ciclo de dependência não é conhecido.
/// </summary>
public sealed class ConhecimentoDosDadosTests
{
    private const string OrigemEscolar = "origem_escolar";

    private readonly FaseCronograma _isencao = FaseDeTeste.Criar(1, "ISENCAO", coletaSolicitacaoIsencao: true);
    private readonly FaseCronograma _inscricao = FaseDeTeste.Criar(2, "INSCRICAO", coletaInscricao: true);
    private readonly FaseCronograma _habilitacao = FaseDeTeste.Criar(5, "HABILITACAO");

    private FaseCronograma[] Cronograma => [_isencao, _inscricao, _habilitacao];

    private static CatalogoDosDadosCitados Catalogo(
        Dictionary<string, string>? fases = null, Dictionary<string, IReadOnlyCollection<string>>? derivados = null, string[]? declarados = null) =>
        new(fases ?? [], declarados ?? [], derivados ?? []);

    private ConhecimentoDosDados Conhecimento(CatalogoDosDadosCitados catalogo, params ColetaDoFormulario[] coletas) =>
        new(coletas, catalogo, Cronograma);

    [Fact(DisplayName = "O dado do próprio formulário é conhecido no ponto, mesmo facultativo")]
    public void ProdutorEOProprioFormulario_EConhecido()
    {
        FormularioDeclarado pedido = ColetaDeTeste.Facultativo("PEDIDO", _isencao);
        ConhecimentoDosDados conhecimento = Conhecimento(Catalogo(), ColetaDeTeste.Coleta(pedido, "renda"));

        conhecimento.NoPonto("renda", new PontoDeUso(_isencao, pedido)).Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
    }

    [Fact(DisplayName = "O dado de formulário obrigatório já alcançado é conhecido")]
    public void ProdutorObrigatorioAlcancado_EConhecido()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        FormularioDeclarado habilitacao = ColetaDeTeste.Obrigatorio("HABILITACAO", _habilitacao);
        ConhecimentoDosDados conhecimento = Conhecimento(
            Catalogo(new() { [OrigemEscolar] = "INSCRICAO" }),
            ColetaDeTeste.Coleta(inscricao, OrigemEscolar),
            ColetaDeTeste.Coleta(habilitacao, "outro"));

        conhecimento.NoPonto(OrigemEscolar, new PontoDeUso(_habilitacao, habilitacao)).Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
    }

    [Fact(DisplayName = "O pedido de isenção em fase própria antes da inscrição conhece a origem escolar da inscrição")]
    public void IsencaoOrdenadaAntesDaInscricao_ConheceAOrigemEscolar()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        FormularioDeclarado pedido = ColetaDeTeste.Facultativo("PEDIDO", _isencao);
        ConhecimentoDosDados conhecimento = Conhecimento(
            Catalogo(new() { [OrigemEscolar] = "INSCRICAO" }),
            ColetaDeTeste.Coleta(inscricao, OrigemEscolar),
            ColetaDeTeste.Coleta(pedido, "renda"));

        conhecimento.NoPonto(OrigemEscolar, new PontoDeUso(_isencao, pedido)).Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
    }

    [Fact(DisplayName = "O dado cuja fase do catálogo é posterior ao ponto não é conhecido")]
    public void FaseDoCatalogoPosterior_NaoEConhecido()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        ConhecimentoDosDados conhecimento = Conhecimento(
            Catalogo(new() { [OrigemEscolar] = "HABILITACAO" }), ColetaDeTeste.Coleta(inscricao, OrigemEscolar));

        conhecimento.NoPonto(OrigemEscolar, new PontoDeUso(_inscricao, inscricao)).Should().Be(ConhecimentoDoDadoNoPonto.ConhecidoEmFasePosterior);
    }

    [Fact(DisplayName = "A fase do catálogo fora do cronograma recusa o dado")]
    public void FaseDoCatalogoForaDoCronograma_Recusa()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        ConhecimentoDosDados conhecimento = Conhecimento(
            Catalogo(new() { [OrigemEscolar] = "FASE_QUE_NAO_EXISTE" }), ColetaDeTeste.Coleta(inscricao, OrigemEscolar));

        conhecimento.NoPonto(OrigemEscolar, new PontoDeUso(_inscricao, inscricao)).Should().Be(ConhecimentoDoDadoNoPonto.FaseDoCatalogoForaDoCronograma);
    }

    [Fact(DisplayName = "O dado só de formulário facultativo de outro ponto não é conhecido")]
    public void ProdutorFacultativoDeOutroPonto_NaoEAlcancado()
    {
        FormularioDeclarado pedido = ColetaDeTeste.Facultativo("PEDIDO", _isencao);
        FormularioDeclarado habilitacao = ColetaDeTeste.Obrigatorio("HABILITACAO", _habilitacao);
        ConhecimentoDosDados conhecimento = Conhecimento(Catalogo(), ColetaDeTeste.Coleta(pedido, "renda"), ColetaDeTeste.Coleta(habilitacao, "outro"));

        conhecimento.NoPonto("renda", new PontoDeUso(_habilitacao, habilitacao)).Should().Be(ConhecimentoDoDadoNoPonto.RespostaNaoAlcancada);
    }

    [Fact(DisplayName = "O dado que ninguém produz, deriva nem situa no catálogo está fora do processo")]
    public void DadoSemOrigem_ForaDoProcesso()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        ConhecimentoDosDados conhecimento = Conhecimento(Catalogo(), ColetaDeTeste.Coleta(inscricao, OrigemEscolar));

        conhecimento.NoPonto("dado_desconhecido", new PontoDeUso(_inscricao, inscricao)).Should().Be(ConhecimentoDoDadoNoPonto.ForaDoProcesso);
    }

    [Theory(DisplayName = "O dado do catálogo sem formulário produtor vale pela fase do catálogo")]
    [InlineData("INSCRICAO", ConhecimentoDoDadoNoPonto.Conhecido)]
    [InlineData("HABILITACAO", ConhecimentoDoDadoNoPonto.ConhecidoEmFasePosterior)]
    public void DadoDoCatalogoSemProdutor_ValePelaFase(string faseDoCatalogo, ConhecimentoDoDadoNoPonto esperado)
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        ConhecimentoDosDados conhecimento = Conhecimento(Catalogo(new() { ["grupo_da_convocacao"] = faseDoCatalogo }), ColetaDeTeste.Coleta(inscricao, OrigemEscolar));

        conhecimento.NoPonto("grupo_da_convocacao", new PontoDeUso(_inscricao, inscricao)).Should().Be(esperado);
    }

    [Fact(DisplayName = "O derivado com todas as dependências conhecidas é conhecido")]
    public void DerivadoComDependenciasConhecidas_EConhecido()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        ConhecimentoDosDados conhecimento = Conhecimento(
            Catalogo(derivados: new() { ["idade"] = ["data_de_nascimento"] }), ColetaDeTeste.Coleta(inscricao, "data_de_nascimento"));

        conhecimento.NoPonto("idade", new PontoDeUso(_inscricao, inscricao)).Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
    }

    [Fact(DisplayName = "O derivado com dependência desconhecida não é conhecido")]
    public void DerivadoComDependenciaDesconhecida_NaoEConhecido()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        ConhecimentoDosDados conhecimento = Conhecimento(
            Catalogo(derivados: new() { ["idade"] = ["data_de_nascimento", "dado_desconhecido"] }), ColetaDeTeste.Coleta(inscricao, "data_de_nascimento"));

        conhecimento.NoPonto("idade", new PontoDeUso(_inscricao, inscricao)).Should().Be(ConhecimentoDoDadoNoPonto.DependenciaDesconhecida);
    }

    [Fact(DisplayName = "O ciclo de dependência entre derivados não é conhecido")]
    public void CicloDeDependencia_NaoEConhecido()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        ConhecimentoDosDados conhecimento = Conhecimento(
            Catalogo(derivados: new() { ["a"] = ["b"], ["b"] = ["a"] }), ColetaDeTeste.Coleta(inscricao, OrigemEscolar));

        conhecimento.NoPonto("a", new PontoDeUso(_inscricao, inscricao)).Should().Be(ConhecimentoDoDadoNoPonto.DependenciaDesconhecida);
    }

    [Fact(DisplayName = "O dado declarado que nenhum formulário coleta está fora do processo, mesmo situado no catálogo")]
    public void DadoDeclaradoSemFormulario_ForaDoProcesso()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        ConhecimentoDosDados conhecimento = Conhecimento(
            Catalogo(new() { ["renda"] = "INSCRICAO" }, declarados: ["renda"]), ColetaDeTeste.Coleta(inscricao, OrigemEscolar));

        conhecimento.NoPonto("renda", new PontoDeUso(_inscricao, inscricao)).Should().Be(ConhecimentoDoDadoNoPonto.ForaDoProcesso);
    }

    [Fact(DisplayName = "O dado declarado e coletado pelo formulário alcançado é conhecido")]
    public void DadoDeclaradoComFormulario_EConhecido()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        ConhecimentoDosDados conhecimento = Conhecimento(
            Catalogo(new() { [OrigemEscolar] = "INSCRICAO" }, declarados: [OrigemEscolar]), ColetaDeTeste.Coleta(inscricao, OrigemEscolar));

        conhecimento.NoPonto(OrigemEscolar, new PontoDeUso(_inscricao, inscricao)).Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
    }

    [Fact(DisplayName = "O dado com formulário produtor e derivado confere as dependências")]
    public void ProdutorEDerivado_ConfereAsDependencias()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        ConhecimentoDosDados conhecimento = Conhecimento(
            Catalogo(derivados: new() { ["idade"] = ["dado_desconhecido"] }), ColetaDeTeste.Coleta(inscricao, "idade"));

        conhecimento.NoPonto("idade", new PontoDeUso(_inscricao, inscricao)).Should().Be(ConhecimentoDoDadoNoPonto.DependenciaDesconhecida);
    }

    [Fact(DisplayName = "O ciclo de dependência não é encoberto pelo formulário produtor")]
    public void ProdutorEmCiclo_NaoEConhecido()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        ConhecimentoDosDados conhecimento = Conhecimento(
            Catalogo(derivados: new() { ["a"] = ["b"], ["b"] = ["a"] }), ColetaDeTeste.Coleta(inscricao, "a", "b"));

        conhecimento.NoPonto("a", new PontoDeUso(_inscricao, inscricao)).Should().Be(ConhecimentoDoDadoNoPonto.DependenciaDesconhecida);
    }

    [Fact(DisplayName = "O dado da escolha de fundamentos é conhecido no próprio pedido de isenção")]
    public void EscolhaDeFundamentos_EConhecidaNoProprioPedido()
    {
        FormularioDeclarado pedido = ColetaDeTeste.Facultativo("PEDIDO", _isencao);
        ConhecimentoDosDados conhecimento = Conhecimento(
            Catalogo(), ColetaDeTeste.Coleta(pedido, "renda") with { DadoDaEscolhaDeFundamentos = "fundamento_da_isencao" });

        conhecimento.NoPonto("fundamento_da_isencao", new PontoDeUso(_isencao, pedido)).Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
    }

    [Fact(DisplayName = "O campo de grupo repetível é dado do formulário que o coleta")]
    public void CampoDeGrupo_EDadoDoFormularioQueOColeta()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        ConhecimentoDosDados conhecimento = Conhecimento(Catalogo(), ColetaDeTeste.ColetaComGrupo(inscricao, "dependentes", "nome_do_dependente"));

        conhecimento.NoPonto("nome_do_dependente", new PontoDeUso(_inscricao, inscricao)).Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
    }

    [Fact(DisplayName = "A fase do catálogo vem da cópia entregue, não do cadastro")]
    public void CatalogoCopiado_NaoMudaComOCadastro()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        ColetaDoFormulario coleta = ColetaDeTeste.Coleta(inscricao, OrigemEscolar);
        PontoDeUso ponto = new(_inscricao, inscricao);

        Conhecimento(Catalogo(new() { [OrigemEscolar] = "INSCRICAO" }), coleta).NoPonto(OrigemEscolar, ponto).Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
        Conhecimento(Catalogo(new() { [OrigemEscolar] = "HABILITACAO" }), coleta).NoPonto(OrigemEscolar, ponto).Should().Be(ConhecimentoDoDadoNoPonto.ConhecidoEmFasePosterior);
    }

    [Fact(DisplayName = "Os dados conhecidos antes do formulário são os dos formulários que ele alcança, sem os dele")]
    public void ConhecidosAntesDoFormulario_SaoOsDosFormulariosAlcancados()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        FormularioDeclarado habilitacao = ColetaDeTeste.Obrigatorio("HABILITACAO", _habilitacao);
        ConhecimentoDosDados conhecimento = Conhecimento(
            Catalogo(), ColetaDeTeste.Coleta(inscricao, OrigemEscolar, "sexo"), ColetaDeTeste.Coleta(habilitacao, "carteira"));

        conhecimento.ConhecidosAntesDoFormulario(new PontoDeUso(_habilitacao, habilitacao)).Should().BeEquivalentTo(OrigemEscolar, "sexo");
    }

    [Fact(DisplayName = "O dado derivado por regra que o processo não deriva não é conhecido")]
    public void DerivadoPorRegraSemRegraNoProcesso_EstaForaDoProcesso()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        CatalogoDosDadosCitados catalogo = Catalogo(fases: new() { ["faixa_etaria"] = "INSCRICAO" }) with { DadosQueExigemCalculo = ["faixa_etaria"] };
        ConhecimentoDosDados conhecimento = Conhecimento(catalogo, ColetaDeTeste.Coleta(inscricao, OrigemEscolar));

        conhecimento.NoPonto("faixa_etaria", new PontoDeUso(_inscricao, inscricao)).Should().Be(ConhecimentoDoDadoNoPonto.ForaDoProcesso);
    }

    [Fact(DisplayName = "O dado derivado por regra que o processo deriva é conhecido")]
    public void DerivadoPorRegraComRegraNoProcesso_EConhecido()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        CatalogoDosDadosCitados catalogo = Catalogo(
            fases: new() { ["faixa_etaria"] = "INSCRICAO" },
            derivados: new() { ["faixa_etaria"] = [OrigemEscolar] }) with
        { DadosQueExigemCalculo = ["faixa_etaria"] };
        ConhecimentoDosDados conhecimento = Conhecimento(catalogo, ColetaDeTeste.Coleta(inscricao, OrigemEscolar));

        conhecimento.NoPonto("faixa_etaria", new PontoDeUso(_inscricao, inscricao)).Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
    }
    [Fact]
    public void AtributoSemCalculoRegistrado_FicaForaDoProcesso()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        CatalogoDosDadosCitados catalogo = Catalogo(fases: new() { ["renda_por_pessoa"] = "INSCRICAO" }) with { DadosQueExigemCalculo = ["renda_por_pessoa"] };
        ConhecimentoDosDados conhecimento = Conhecimento(catalogo, ColetaDeTeste.Coleta(inscricao, OrigemEscolar));

        conhecimento.NoPonto("renda_por_pessoa", new PontoDeUso(_inscricao, inscricao)).Should().Be(ConhecimentoDoDadoNoPonto.ForaDoProcesso);
    }

    [Fact]
    public void AtributoComCalculoRegistrado_EConhecido()
    {
        FormularioDeclarado inscricao = ColetaDeTeste.Obrigatorio("INSCRICAO", _inscricao);
        CatalogoDosDadosCitados catalogo = Catalogo(fases: new() { ["faixa_etaria"] = "INSCRICAO" },
            derivados: new() { ["faixa_etaria"] = [OrigemEscolar] }) with
        { DadosQueExigemCalculo = ["faixa_etaria"] };
        ConhecimentoDosDados conhecimento = Conhecimento(catalogo, ColetaDeTeste.Coleta(inscricao, OrigemEscolar));

        conhecimento.NoPonto("faixa_etaria", new PontoDeUso(_inscricao, inscricao)).Should().Be(ConhecimentoDoDadoNoPonto.Conhecido);
    }

}
