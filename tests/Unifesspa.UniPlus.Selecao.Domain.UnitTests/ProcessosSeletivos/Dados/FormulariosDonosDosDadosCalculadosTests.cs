namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados.ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste;

/// <summary>De qual formulário é cada dado calculado no envio: o que coleta uma dependência na fase em que o dado fica conhecido.</summary>
public sealed class FormulariosDonosDosDadosCalculadosTests
{
    private const string Intermediario = "DERIVADO_INTERMEDIARIO";
    private const string MenorCodigo = "AAA_COMPLEMENTO";
    private const string DependenciaDoMenorCodigo = "DEPENDENCIA_DO_MENOR_CODIGO";

    private readonly ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste _cenario = Criar();

    private string? Dono(string dado, params (string Derivado, string[] Dependencias)[] derivados) =>
        Dono(_cenario, dado, derivados);

    private static string? Dono(ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario, string dado, params (string Derivado, string[] Dependencias)[] derivados)
    {
        Dictionary<string, IReadOnlyCollection<string>> dependencias = derivados.ToDictionary(
            static d => d.Derivado, static d => (IReadOnlyCollection<string>)d.Dependencias, StringComparer.Ordinal);
        string fase = cenario.FaseDaInscricao.Codigo;
        CatalogoDosDadosCitados catalogo = new(
            derivados.Select(static d => d.Derivado).Append(Intermediario).Distinct().ToDictionary(static d => d, _ => fase, StringComparer.Ordinal),
            [DadoDaInscricao, DadoDaIsencao, DadoDaHabilitacao, DependenciaDoMenorCodigo],
            dependencias);
        ConfiguracaoDeclarada configuracao = cenario.Processo.Declaracao();

        return FormulariosDonosDosDadosCalculados.Resolver(configuracao, ConhecimentoDosDados.Da(configuracao, catalogo), derivados.Select(static d => d.Derivado))
            .SingleOrDefault(d => d.Dado == dado)?.FormularioCodigo;
    }

    [Fact(DisplayName = "O dado calculado é do formulário da inscrição que coleta a dependência dele")]
    public void DependenciaColetadaNoFormularioDaInscricao_DonoEEsseFormulario() =>
        Dono("CALCULADO_FAIXA_ETARIA", ("CALCULADO_FAIXA_ETARIA", [DadoDaInscricao])).Should().Be("INSCRICAO");

    [Fact(DisplayName = "O dado calculado é do formulário da inscrição que coleta uma dependência da cadeia")]
    public void DependenciaDaCadeia_DonoEOFormularioQueColetaOFimDaCadeia() =>
        Dono("CALCULADO_UF_RESIDENCIA", ("CALCULADO_UF_RESIDENCIA", [Intermediario]), (Intermediario, [DadoDaInscricao])).Should().Be("INSCRICAO");

    [Fact(DisplayName = "O formulário facultativo, que o envio não prepara, nunca é dono: vale o formulário que produz o CPF")]
    public void DependenciaSoNoFormularioFacultativo_ValeOFormularioQueProduzOCpf() =>
        Dono("CALCULADO_FAIXA_ETARIA", ("CALCULADO_FAIXA_ETARIA", [DadoDaIsencao])).Should().Be(FormularioQueProduzOCpf());

    [Fact(DisplayName = "Dependência coletada só em formulário de fase posterior à inscrição não o faz dono: vale o formulário que produz o CPF")]
    public void DependenciaNaHabilitacao_ValeOFormularioQueProduzOCpf() =>
        Dono("CALCULADO_FAIXA_ETARIA", ("CALCULADO_FAIXA_ETARIA", [DadoDaHabilitacao])).Should().Be(FormularioQueProduzOCpf());

    [Fact(DisplayName = "Sem dependência coletada, o dado é do formulário da inscrição que produz o CPF")]
    public void SemDependenciaColetada_ValeOFormularioQueProduzOCpf() =>
        Dono("CALCULADO_MUNICIPIO_RESIDENCIA", ("CALCULADO_MUNICIPIO_RESIDENCIA", [])).Should().Be(FormularioQueProduzOCpf());

    [Fact(DisplayName = "Todo derivado do sistema tem formulário dono")]
    public void DerivadosDoSistema_TodosTemDono()
    {
        ConfiguracaoDeclarada configuracao = _cenario.Processo.Declaracao();
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(configuracao, new CatalogoDosDadosCitados(
            DerivadosDoSistema.Dependencias.Keys.ToDictionary(static d => d, _ => _cenario.FaseDaInscricao.Codigo, StringComparer.Ordinal),
            [DadoDaInscricao], new Dictionary<string, IReadOnlyCollection<string>>()));

        FormulariosDonosDosDadosCalculados.Resolver(configuracao, conhecimento, DerivadosDoSistema.Dependencias.Keys).Select(static d => d.Dado)
            .Should().Contain(DerivadosDoSistema.Dependencias.Keys);
    }

    [Fact(DisplayName = "Todo dado que o envio grava como calculado tem formulário dono na versão publicável")]
    public void DadosQueOEnvioGravaComoCalculados_TodosTemDono()
    {
        ConfiguracaoDeclarada configuracao = _cenario.Processo.Declaracao();
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(configuracao, new CatalogoDosDadosCitados(
            new Dictionary<string, string>(), [DadoDaInscricao], new Dictionary<string, IReadOnlyCollection<string>>()));
        string[] gravadosNoEnvio = [ModalidadeDoCandidato.Dado, ModalidadeDoCandidato.DadoSegundaOpcao, "FAIXA_ETARIA", "UF_RESIDENCIA", "MUNICIPIO_RESIDENCIA"];

        FormulariosDonosDosDadosCalculados.Resolver(configuracao, conhecimento).Select(static d => d.Dado)
            .Should().Contain(gravadosNoEnvio);
    }

    [Fact(DisplayName = "Com dois formulários da inscrição que coletam dependências do mesmo dado, vale o de menor código, ainda que declarado por último")]
    public void DoisFormulariosDaInscricao_ValeOMenorCodigo() =>
        Dono(ComFormularioDeMenorCodigoDeclaradoPorUltimo(), "CALCULADO_FAIXA_ETARIA", ("CALCULADO_FAIXA_ETARIA", [DadoDaInscricao, DependenciaDoMenorCodigo]))
            .Should().Be(MenorCodigo);

    [Fact(DisplayName = "Dependência coletada só no segundo formulário da inscrição faz dele o dono")]
    public void DependenciaSoNoSegundoFormularioDaInscricao_DonoEEsseFormulario() =>
        Dono(ComDoisFormulariosDaInscricao(), "CALCULADO_FAIXA_ETARIA", ("CALCULADO_FAIXA_ETARIA", [DadoDaIsencao])).Should().Be("ISENCAO_TAXA");

    private static ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste ComFormularioDeMenorCodigoDeclaradoPorUltimo()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = Criar();
        CodigoDoFormulario codigo = CodigoDoFormulario.Criar(MenorCodigo).Value!;
        cenario.Processo.DefinirFormulario(new FormularioDeclarado(codigo, cenario.FaseDaInscricao.Id, true), "Complemento", FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.IsencaoTaxa), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.IsencaoTaxa)).Select(static pagina => pagina.Codigo)]))
            .IsSuccess.Should().BeTrue();
        cenario.Processo.DefinirDadosColetados(codigo, [ApoioFormulariosDoProcesso.Item(DependenciaDoMenorCodigo, 0)], Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, null).IsSuccess.Should().BeTrue();
        return cenario;
    }

    private static ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste ComDoisFormulariosDaInscricao()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = Criar();
        PapelDoFormularioDeTeste papel = PapelDoFormularioDeTeste.IsencaoTaxa;
        cenario.Processo.DefinirFormulario(new FormularioDeclarado(FormularioDeTeste.CodigoDoPapel(papel), cenario.FaseDaInscricao.Id, true), "Isenção", FormularioDeTeste.Paginas(papel), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (FormularioDeTeste.Paginas(papel)).Select(static pagina => pagina.Codigo)]))
            .IsSuccess.Should().BeTrue();
        return cenario;
    }

    private string FormularioQueProduzOCpf() =>
        ConhecimentoDosDados.Da(_cenario.Processo.Declaracao(), new CatalogoDosDadosCitados(new Dictionary<string, string>(), [], new Dictionary<string, IReadOnlyCollection<string>>()))
            .Coletas.Where(c => c.Produz(ConjuntoBasicoDaInscricao.Cpf)).Select(static c => c.Formulario.Codigo.Valor).Order(StringComparer.Ordinal).First();
}
