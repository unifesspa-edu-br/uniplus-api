namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

public sealed class GravacaoDosTermosComCatalogoTests
{
    [Fact]
    public void Gravar_CatalogoVazioECondicaoCitaDadoDaClassificacao_RecusaDadoDesconhecido()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        Result resultado = processo.DefinirTermosDoFormulario(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao),
            [TermoQueCita("MODALIDADE_CONVOCACAO")], CatalogoDosDadosCitados.Vazio);
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact]
    public void Gravar_CatalogoNulo_LancaExcecao()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        Action gravar = () => processo.DefinirTermosDoFormulario(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), [], null!);
        gravar.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("catalogo");
    }

    [Fact]
    public void PlanejarTermos_CatalogoNulo_LancaExcecao()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        Action planejar = () => RegrasDosFormularios.PlanejarTermos(processo.Declaracao(), FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), [], null!, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DosTermosEnviados([]));
        planejar.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("catalogo");
    }

    [Fact]
    public void Gravar_DadoQueExigeCalculoSemRegraDoProcesso_RecusaDadoNaoConhecido()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        CatalogoDosDadosCitados catalogo = CatalogoDosDadosCitados.Vazio with { DadosCalculados = ["SEM_REGRA"], DadosQueExigemCalculo = ["SEM_REGRA"] };
        Result resultado = processo.DefinirTermosDoFormulario(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), [TermoQueCita("SEM_REGRA")], catalogo);
        FieldError erro = resultado.Errors.Should().ContainSingle().Subject;
        erro.Field.Should().Be("termos[0].regras.exibicao[0][0].dado");
        erro.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact]
    public void Gravar_InscricaoCitaDadoCalculadoNaHabilitacao_RecusaDadoPosterior()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        CatalogoDosDadosCitados catalogo = Catalogo("RESULTADO", "HABILITACAO");
        Result resultado = cenario.Processo.DefinirTermosDoFormulario(FormularioDeTeste.FormularioDaInscricao, [TermoQueCita("RESULTADO")], catalogo);
        FieldError erro = resultado.Errors.Should().ContainSingle().Subject;
        erro.Field.Should().Be("termos[0].regras.exibicao[0][0].dado");
        erro.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Fact]
    public void Gravar_HabilitacaoCitaDadoCalculadoNaInscricao_AceitaEGravaTermo()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        CatalogoDosDadosCitados catalogo = Catalogo("RESULTADO", cenario.FaseDaInscricao.Codigo);
        Result resultado = cenario.Processo.DefinirTermosDoFormulario(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), [TermoQueCita("RESULTADO")], catalogo);
        resultado.IsSuccess.Should().BeTrue();
        cenario.Processo.TermosExigidos.Should().ContainSingle();
    }

    [Fact]
    public void Gravar_FormularioSemFaseECondicaoDesconhecida_ContinuaRecusandoCitacao()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        Result resultado = processo.DefinirTermosDoFormulario(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao),
            [TermoQueCita("INEXISTENTE")], CatalogoDosDadosCitados.Vazio);
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact]
    public void Gravar_FaseDoDadoAusenteDoCronograma_NaoRecusaComoPosterior()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        Result resultado = cenario.Processo.DefinirTermosDoFormulario(FormularioDeTeste.FormularioDaInscricao,
            [TermoQueCita("RESULTADO")], Catalogo("RESULTADO", "FASE_AUSENTE"));
        resultado.Errors.Should().NotContain(erro => erro.Error.Code == GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Fact]
    public void Gravar_TermosDuplicadosComDadoPosteriorEDadoDesconhecido_OrdenaTodasAsRecusas()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        Result resultado = cenario.Processo.DefinirTermosDoFormulario(FormularioDeTeste.FormularioDaInscricao,
            [TermoQueCita("RESULTADO"), TermoQueCita("INEXISTENTE")], Catalogo("RESULTADO", "HABILITACAO"));
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(TermoFormularioErrorCodes.CodigoDuplicado,
            TermoFormularioErrorCodes.OrdemDuplicada, GrafoFormularioErrorCodes.CitaDadoPosterior, GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact]
    public void Gravar_DadoCalculadoComDependenciaPosterior_RecusaDadoPosterior()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string> { ["CALCULADO"] = cenario.FaseDaInscricao.Codigo, ["RESULTADO"] = "HABILITACAO" },
            [], new Dictionary<string, IReadOnlyCollection<string>> { ["CALCULADO"] = ["RESULTADO"] })
        { DadosCalculados = ["CALCULADO", "RESULTADO"] };
        Result resultado = cenario.Processo.DefinirTermosDoFormulario(FormularioDeTeste.FormularioDaInscricao, [TermoQueCita("CALCULADO")], catalogo);
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Fact]
    public void Gravar_DadoCalculadoDependeDeDadoNaoAlcancavel_RecusaCitacao()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        CatalogoDosDadosCitados catalogo = new(new Dictionary<string, string>(), [],
            new Dictionary<string, IReadOnlyCollection<string>> { ["CALCULADO"] = ["NAO_ALCANCAVEL"] })
        { DadosCalculados = ["CALCULADO"] };
        Result resultado = cenario.Processo.DefinirTermosDoFormulario(FormularioDeTeste.FormularioDaInscricao, [TermoQueCita("CALCULADO")], catalogo);
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact]
    public void Gravar_FormularioSemFase_IgnoraFaseDoDadoMasRecusaCitacaoDesconhecida()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        Result resultado = processo.DefinirTermosDoFormulario(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao),
            [TermoQueCita("RESULTADO"), TermoQueCita("INEXISTENTE", 1)], Catalogo("RESULTADO", "HABILITACAO"));
        FieldError erro = resultado.Errors.Should().ContainSingle().Subject;
        erro.Field.Should().Be("termos[1].regras.exibicao[0][0].dado");
        erro.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact]
    public void Gravar_FormularioComFaseRemovidaDoCronograma_IgnoraFaseMasRecusaCitacaoDesconhecida()
    {
        ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste cenario = ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste.Criar();
        ConfiguracaoDeclarada original = cenario.Processo.Declaracao();
        CronogramaDeclarado cronograma = new(original.Cronograma.Localidade, original.Cronograma.AlgoritmoContagemPrazo, [cenario.FaseDaInscricao]);
        ConfiguracaoDeclarada configuracao = new(original.Identidade, cronograma, original.Avaliacao, original.Vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa);
        Result<MudancaDaConfiguracao> resultado = RegrasDosFormularios.PlanejarTermos(configuracao, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao),
            [TermoQueCita("RESULTADO"), TermoQueCita("INEXISTENTE", 1)], Catalogo("RESULTADO", "HABILITACAO"), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DosTermosEnviados([TermoQueCita("RESULTADO").Declarado, TermoQueCita("INEXISTENTE", 1).Declarado]));
        FieldError erro = resultado.Errors.Should().ContainSingle().Subject;
        erro.Field.Should().Be("termos[1].regras.exibicao[0][0].dado");
        erro.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 1)]
    public void ConferirTermos_CodigoRepetidoECitacaoNaSegundaOcorrencia_ApontaIndiceEnviado(int primeiraOrdem, int segundaOrdem)
    {
        ProcessoSeletivo processo = ComHabilitacao();
        TermoDeclarado primeiro = TermoQueCita("RESULTADO", primeiraOrdem).Declarado with { Codigo = "A" };
        TermoDeclarado segundo = TermoQueCita("INEXISTENTE", segundaOrdem).Declarado with { Codigo = "A" };
        TermoDeclarado[] termos = [primeiro, segundo];
        Result resultado = RegrasDosFormularios.ConferirTermos(processo.Declaracao(), FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao),
            termos, Catalogo("RESULTADO", "HABILITACAO"), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DosTermosEnviados(termos), new HashSet<string>(StringComparer.Ordinal), []);
        resultado.Errors.Should().Contain(e => e.Error.Code == TermoFormularioErrorCodes.CodigoDuplicado);
        resultado.Errors.Should().ContainSingle(e => e.Error.Code == GrafoFormularioErrorCodes.CitaDadoNaoConhecido)
            .Which.Field.Should().Be("termos[1].regras.exibicao[0][0].dado");
    }

    private static CatalogoDosDadosCitados Catalogo(string dado, string fase) =>
        new(new Dictionary<string, string> { [dado] = fase }, [], new Dictionary<string, IReadOnlyCollection<string>>()) { DadosCalculados = [dado] };
}
