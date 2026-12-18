namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

/// <summary>
/// A recusa transitória do efeito suspensivo: enquanto o sistema não suspende as fases seguintes, a configuração que declara
/// um recurso com efeito suspensivo é recusada, na publicação e na retificação, que passam pela mesma conferência. A opção
/// sem efeito suspensivo, a única dos processos já publicados, continua aceita.
/// </summary>
public sealed class EfeitoSuspensivoAindaNaoAceitoTests
{
    private const string SemEfeito = "SEM_EFEITO_SUSPENSIVO";

    [Theory(DisplayName = "O recurso da fase com efeito suspensivo é recusado no campo dele, e sem efeito suspensivo é aceito")]
    [InlineData("PARA_TODOS_OS_RECURSOS", true)]
    [InlineData("UNIDADE_DECIDE_EM_CADA_RECURSO", true)]
    [InlineData(SemEfeito, false)]
    public void RecursoDaFase_SoRecusaOEfeitoQueSuspende(string efeito, bool recusado)
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao("RECURSO", true, false, efeitoSuspensivo: efeito);

        IReadOnlyList<FieldError> causas = EfeitoSuspensivoAindaNaoAceito.Causas(configuracao);

        causas.Select(static c => (c.Field, c.Error.Code)).Should().Equal(
            recusado ? [("fases[0].regraRecurso.efeitoSuspensivo", EfeitoSuspensivoErrorCodes.AindaNaoAceito)] : []);
    }

    [Theory(DisplayName = "O recurso da etapa com efeito suspensivo é recusado no campo dele, e sem efeito suspensivo é aceito")]
    [InlineData("PARA_TODOS_OS_RECURSOS", true)]
    [InlineData("UNIDADE_DECIDE_EM_CADA_RECURSO", true)]
    [InlineData(SemEfeito, false)]
    public void RecursoDaEtapa_SoRecusaOEfeitoQueSuspende(string efeito, bool recusado)
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.ComEtapa("RECURSO", true, false, efeito);

        IReadOnlyList<FieldError> causas = EfeitoSuspensivoAindaNaoAceito.Causas(configuracao);

        causas.Select(static c => (c.Field, c.Error.Code)).Should().Equal(
            recusado ? [("etapas[0].recursos[0].efeitoSuspensivo", EfeitoSuspensivoErrorCodes.AindaNaoAceito)] : []);
    }

    [Fact(DisplayName = "A mensagem diz em português que o efeito suspensivo ainda não é aceito e o que declarar")]
    public void Mensagem_DizQueOEfeitoAindaNaoEAceito()
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao("RECURSO", true, false, efeitoSuspensivo: "PARA_TODOS_OS_RECURSOS");

        string mensagem = EfeitoSuspensivoAindaNaoAceito.Causas(configuracao).Single().Error.Message;

        mensagem.Should().Contain("efeito suspensivo, que ainda não é aceito").And.Contain("sem efeito suspensivo");
    }

    [Fact(DisplayName = "A regra de recurso da fase que a leitura recusou não é julgada pelo efeito")]
    public void RegraDaFaseRecusadaNaLeitura_NaoJulgaOEfeito()
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao("RECURSO", true, false, efeitoSuspensivo: "PARA_TODOS_OS_RECURSOS");
        FieldError erro = new("fases[0].regraRecurso", new DomainError("erro", "Recusado."));
        ConfiguracaoDeclarada recusada = configuracao.ComOrigemDoDocumento(OrigemNoDocumento.SoComPartesRecusadas([new ParteRecusada("fases[0].regraRecurso", null, 0, erro)]));

        EfeitoSuspensivoAindaNaoAceito.Causas(recusada).Should().BeEmpty();
    }

    [Fact(DisplayName = "A conferência dos recursos soma a recusa às demais, depois delas")]
    public void ConferenciaDosRecursos_AcumulaARecusaComAsDemais()
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao(null, null, false, efeitoSuspensivo: "PARA_TODOS_OS_RECURSOS");
        ContextoDaConferencia contexto = ContextoDaConferencia.De(configuracao, CadastrosDeTeste.Padrao);

        string[] codigos = [.. CausasQueImpedemCongelar.Assuntos.Single(static a => a.Nome == NomeDoAssunto.Recursos).Causas(contexto)
            .Select(static c => c.Error.Code)
            .Where(static codigo => codigo == FormularioDoRecursoErrorCodes.NaoDeclarado || codigo == EfeitoSuspensivoErrorCodes.AindaNaoAceito)];

        codigos.Should().Equal(FormularioDoRecursoErrorCodes.NaoDeclarado, EfeitoSuspensivoErrorCodes.AindaNaoAceito);
    }

    [Theory(DisplayName = "A conferência que congela, comum à publicação e à retificação, recusa o efeito suspensivo e aceita sem ele")]
    [InlineData("PARA_TODOS_OS_RECURSOS", true)]
    [InlineData("UNIDADE_DECIDE_EM_CADA_RECURSO", true)]
    [InlineData(SemEfeito, false)]
    public void ConferenciaQueCongela_RecusaOEfeito_PontoUnicoDaPublicacaoEDaRetificacao(string efeito, bool recusado)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: ApoioDosFormulariosDosRecursos.FaseComRecurso(null, efeito));

        Result<ConfiguracaoAptaACongelar> resultado = ConfiguracaoAptaACongelar.Conferir(processo.Id, processo.Declaracao(), CadastrosDeTeste.Para(processo));

        resultado.Errors.Select(static e => e.Error.Code).Contains(EfeitoSuspensivoErrorCodes.AindaNaoAceito).Should().Be(recusado);
    }

    [Theory(DisplayName = "O painel de conformidade concorda com a conferência sobre o efeito suspensivo")]
    [InlineData("PARA_TODOS_OS_RECURSOS", false)]
    [InlineData("UNIDADE_DECIDE_EM_CADA_RECURSO", false)]
    [InlineData(SemEfeito, true)]
    public void Painel_ConcordaComAConferencia(string efeito, bool conforme)
    {
        ConfiguracaoDeclarada configuracao = ApoioDosFormulariosDosRecursos.Configuracao("RECURSO", true, false, efeitoSuspensivo: efeito);
        ContextoDaConferencia contexto = ContextoDaConferencia.De(configuracao, CadastrosDeTeste.Padrao);

        bool item = ChecklistDeConformidade.AvaliarConformidade(configuracao, CadastrosDeTeste.Padrao)
            .Single(static i => i.Codigo == "cronograma_efeito_suspensivo_aceito").Ok;
        bool semCausa = CausasQueImpedemCongelar.Assuntos.Single(static a => a.Nome == NomeDoAssunto.Recursos)
            .Causas(contexto).All(static c => c.Error.Code != EfeitoSuspensivoErrorCodes.AindaNaoAceito);

        item.Should().Be(conforme);
        semCausa.Should().Be(conforme);
    }
}
