namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

public sealed class RecusasDaGravacaoDePaginasECamposTests
{
    private const string Modalidade = "MODALIDADE_CONVOCACAO";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefinirDadosColetados_CitacoesRepetidasNoGrupo_RecusaCadaCitacao(bool citarNoGrupo)
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        PredicadoDnf predicado = ExibicaoDeTeste.Quando(Modalidade, Operador.Igual, "AC");
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("FAMILIA", 0).ExibidoQuando(citarNoGrupo ? predicado : null)
            .ComCampos(DadoColetadoDeTeste.Coletando("MEMBRO", 0).ExibidoQuando(predicado).Construir(),
                DadoColetadoDeTeste.Coletando("PARENTE", 1).ExibidoQuando(citarNoGrupo ? null : predicado).Construir()).Construir();
        Result resultado = cenario.Processo.DefinirDadosColetados(FormularioDeTeste.FormularioDaInscricao, [], Catalogo(), [grupo]);
        resultado.Errors.Should().HaveCount(2);
        resultado.Errors.Should().OnlyContain(e => e.Error.Code == GrafoFormularioErrorCodes.CitaDadoPosterior && e.Origem == Modalidade);
        resultado.Errors.Select(static e => e.Field).Should().Equal(citarNoGrupo
            ? ["grupos[0].exibicao[0][0].codigoDoDado", "grupos[0].subitens[0].exibicao[0][0].codigoDoDado"]
            : ["grupos[0].subitens[0].exibicao[0][0].codigoDoDado", "grupos[0].subitens[1].exibicao[0][0].codigoDoDado"]);
    }

    [Fact]
    public void DefinirDadosColetados_GrupoComCodigoDeDadoDaInscricao_Recusa()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("TEM_RENDA", 0)
            .ComCampos(DadoColetadoDeTeste.Coletando("MEMBRO", 0).Construir()).Construir();

        Result resultado = cenario.Processo.DefinirDadosColetados(
            FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), [], Catalogo(), [grupo]);

        resultado.Errors.Should().Contain(e => e.Error.Code == GrafoFormularioErrorCodes.DadoDuplicado);
    }

    [Fact]
    public void CitaveisComOsDadosCalculados_ComCatalogoNulo_LancaExcecao()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        FormularioDeclarado declarado = FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Inscricao, cenario.FaseDaInscricao.Id);
        Action conferir = () => CitacoesDosFormularios.CitaveisComOsDadosCalculados(cenario.Processo.Declaracao(), declarado, null!, []);
        conferir.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("catalogo");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InscricaoQueCitaModalidadeDaConvocacao_RecusaUmaVezPorFasePosterior(bool pagina)
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        Result resultado = Gravar(cenario, PapelDoFormularioDeTeste.Inscricao, pagina, Modalidade, Catalogo());
        ConferirRecusa(resultado, pagina, GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Theory]
    [InlineData(PapelDoFormularioDeTeste.Inscricao, true)]
    [InlineData(PapelDoFormularioDeTeste.Inscricao, false)]
    [InlineData(PapelDoFormularioDeTeste.Habilitacao, true)]
    [InlineData(PapelDoFormularioDeTeste.Habilitacao, false)]
    public void FormularioQueCitaDadoInexistente_RecusaUmaVez(PapelDoFormularioDeTeste papel, bool pagina)
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        Result resultado = Gravar(cenario, papel, pagina, "INEXISTENTE", Catalogo());
        ConferirRecusa(resultado, pagina, GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HabilitacaoQueCitaModalidadeComCatalogoVazio_RecusaDadoDesconhecido(bool pagina)
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        Result resultado = Gravar(cenario, PapelDoFormularioDeTeste.Habilitacao, pagina, Modalidade, CatalogoDosDadosCitados.Vazio);
        ConferirRecusa(resultado, pagina, GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HabilitacaoQueCitaDadoSemCalculoNoProcesso_RecusaDadoDesconhecido(bool pagina)
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        CatalogoDosDadosCitados catalogo = CatalogoDosDadosCitados.Vazio with { DadosCalculados = ["FAIXA_DE_RENDA"], DadosQueExigemCalculo = ["FAIXA_DE_RENDA"] };
        Result resultado = Gravar(cenario, PapelDoFormularioDeTeste.Habilitacao, pagina, "FAIXA_DE_RENDA", catalogo);
        ConferirRecusa(resultado, pagina, GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact]
    public void DefinirFormulario_ComCatalogoNulo_LancaExcecao()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        FormularioDeclarado declarado = FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Inscricao, cenario.FaseDaInscricao.Id);
        Action gravar = () => cenario.Processo.DefinirFormulario(declarado, null, FormularioDeTeste.Paginas(), null, null, null, null!);
        gravar.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("catalogo");
    }

    [Fact]
    public void DefinirDadosColetados_ComCatalogoNulo_LancaExcecao()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        Action gravar = () => cenario.Processo.DefinirDadosColetados(FormularioDeTeste.FormularioDaInscricao, [], null!);
        gravar.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("catalogo");
    }

    [Fact]
    public void ConferirFormulario_ComCatalogoNulo_LancaExcecao()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        FormularioDeclarado declarado = FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Inscricao, cenario.FaseDaInscricao.Id);
        Action conferir = () => RegrasDosFormularios.ConferirFormulario(cenario.Processo.Declaracao(), declarado, null, [], null!);
        conferir.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("catalogo");
    }

    [Fact]
    public void ConferirDadosColetados_ComCatalogoNulo_LancaExcecao()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        FormularioProcesso formulario = cenario.Processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!;
        Action conferir = () => RegrasDaColeta.ConferirDadosColetados(cenario.Processo.Declaracao(), formulario, [], [], null!);
        conferir.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("catalogo");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PaginaSemFaseConhecida_CitaDadoInexistenteEContinuaRecusada(bool faseForaDoCronograma)
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        Guid? fase = faseForaDoCronograma ? Guid.NewGuid() : null;
        FormularioDeclarado declarado = FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Inscricao, fase);
        IReadOnlyList<FieldError> erros = RegrasDosFormularios.ConferirFormulario(cenario.Processo.Declaracao(), declarado, null, Paginas("INEXISTENTE", true), Catalogo());
        erros.Should().ContainSingle(erro => erro.Error.Code == GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        erros.Should().NotContain(erro => erro.Error.Code == GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CampoSemFaseConhecida_CitaDadoInexistenteEContinuaRecusado(bool faseForaDoCronograma)
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        ProcessoSeletivo processo = faseForaDoCronograma ? cenario.Processo : ComHabilitacao();
        ConfiguracaoDeclarada original = processo.Declaracao();
        ConfiguracaoDeclarada configuracao = faseForaDoCronograma ? SemFaseDaHabilitacao(original, cenario) : original;
        FormularioProcesso formulario = processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!;
        DadoColetado item = Opcional("CERTIFICADO", 0, Predicado("INEXISTENTE", true));
        Result resultado = RegrasDaColeta.ConferirDadosColetados(configuracao, formulario, [item], [], Catalogo());
        resultado.Errors.Should().ContainSingle(erro => erro.Error.Code == GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        resultado.Errors.Should().NotContain(erro => erro.Error.Code == GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    private static ConfiguracaoDeclarada SemFaseDaHabilitacao(ConfiguracaoDeclarada original, ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario)
    {
        CronogramaDeclarado cronograma = new(original.Cronograma.Localidade, original.Cronograma.AlgoritmoContagemPrazo, [cenario.FaseDaInscricao]);
        return new(original.Identidade, cronograma, original.Avaliacao, original.Vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa);
    }

    private static Result Gravar(ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario, PapelDoFormularioDeTeste papel, bool pagina, string dado, CatalogoDosDadosCitados catalogo)
    {
        Guid fase = papel == PapelDoFormularioDeTeste.Inscricao ? cenario.FaseDaInscricao.Id : cenario.FaseDaHabilitacao.Id;
        FormularioDeclarado declarado = FormularioDeTeste.DeclaradoNoPapel(papel, fase);
        return pagina
            ? cenario.Processo.DefinirFormulario(declarado, null, Paginas(dado), null, null, null, catalogo)
            : cenario.Processo.DefinirDadosColetados(declarado.Codigo, [Opcional("CERTIFICADO", 0, ExibicaoDeTeste.Quando(dado, Operador.Igual, "AC"))], catalogo);
    }

    private static void ConferirRecusa(Result resultado, bool pagina, string codigo)
    {
        FieldError erro = resultado.Errors.Should().ContainSingle().Subject;
        erro.Error.Code.Should().Be(codigo);
        if (codigo == GrafoFormularioErrorCodes.CitaDadoPosterior) erro.Field.Should().Be(pagina ? "paginas[1]" : "itens[0].exibicao[0][0].codigoDoDado");
    }

    private static CatalogoDosDadosCitados Catalogo() =>
        new(new Dictionary<string, string> { [Modalidade] = "HABILITACAO" }, [], new Dictionary<string, IReadOnlyCollection<string>>()) { DadosCalculados = [Modalidade] };

    private static PredicadoDnf Predicado(string dado, bool incluirModalidade) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([.. (incluirModalidade ? new[] { Modalidade, dado } : [dado])
            .Select(static codigo => (0, CondicaoDnf.Criar(codigo, Operador.Igual, JsonSerializer.SerializeToElement("AC")).Value!))]).Value!;

    private static IReadOnlyList<PaginaDoFormulario> Paginas(string dado, bool incluirModalidade = false) =>
    [
        FormularioDeTeste.Paginas()[0],
        PaginaDoFormulario.Criar(new PaginaEstrutura("DADOS", 1, TipoPaginaFormulario.Secao, null), "Dados", null, null,
            Predicado(dado, incluirModalidade)).Value!,
        FormularioDeTeste.Paginas()[^1],
    ];
}
