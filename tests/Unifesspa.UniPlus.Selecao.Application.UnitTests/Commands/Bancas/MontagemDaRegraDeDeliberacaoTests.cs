namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class MontagemDaRegraDeDeliberacaoTests
{
    [Fact(DisplayName = "Regra ausente é rascunho: a montagem a aceita sem regra")]
    public void Montar_SemRegraDeclarada_AceitaSemRegra()
    {
        Result<RegraDeDeliberacao?> resultado = MontagemDaRegraDeDeliberacao.Montar(null, "bancas[0]");

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().BeNull();
    }

    [Fact(DisplayName = "Regra válida é montada com o que o edital declarou")]
    public void Montar_RegraValida_MontaARegra()
    {
        Result<RegraDeDeliberacao?> resultado = MontagemDaRegraDeDeliberacao.Montar(RegrasDeDeliberacaoDeTeste.Valida(), "bancas[0]");

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Modo.Codigo().Should().Be("COLEGIADA_COM_VOTACAO");
        resultado.Value.Integrantes.Should().Be(3);
        resultado.Value.Suplentes.Should().Be(1);
        resultado.Value.Quorum.Should().Be(2);
        (resultado.Value.Criterio?.Codigo()).Should().Be("MAIORIA_SIMPLES");
        (resultado.Value.Desempate?.Codigo()).Should().Be("VOTO_DA_PRESIDENCIA");
        (resultado.Value.Encerramento?.Codigo()).Should().Be("PRESIDENCIA_NO_QUORUM");
        resultado.Value.SemUnanimidade.Should().BeNull();
    }

    [Fact(DisplayName = "Cada violação da regra sai sob o caminho da banca, e todas juntas")]
    public void Montar_RegraComViolacoes_AcumulaOsCamposSobOCaminhoDaBanca()
    {
        Result<RegraDeDeliberacao?> resultado = MontagemDaRegraDeDeliberacao.Montar(
            RegrasDeDeliberacaoDeTeste.ComTresViolacoes(), "fases[1].bancasRequeridas[2]");

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(static erro => erro.Field).Should().BeEquivalentTo(
        [
            "fases[1].bancasRequeridas[2].regraDeDeliberacao.integrantes",
            "fases[1].bancasRequeridas[2].regraDeDeliberacao.criterio",
            "fases[1].bancasRequeridas[2].regraDeDeliberacao.encerramento",
        ]);
    }

    [Fact(DisplayName = "O ato individual sem votação do recurso é montado como veio")]
    public void Montar_AtoIndividualSemVotacao_MontaARegra()
    {
        Result<RegraDeDeliberacao?> resultado = MontagemDaRegraDeDeliberacao.Montar(RegrasDeDeliberacaoDeTeste.AtoIndividual(), "bancas[0]");

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Quorum.Should().BeNull();
    }

    [Fact(DisplayName = "O ato individual com a votação do recurso inteira é montado com o quórum declarado")]
    public void Montar_AtoIndividualComVotacaoInteira_MontaARegraComOQuorum()
    {
        Result<RegraDeDeliberacao?> resultado = MontagemDaRegraDeDeliberacao.Montar(
            RegrasDeDeliberacaoDeTeste.AtoIndividualComVotacaoDoRecurso(), "bancas[0]");

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.QuorumExigido.Should().Be(2);
    }

    [Fact(DisplayName = "O ato individual que declara só o quórum recusa o critério e o encerramento sob o caminho da banca")]
    public void Montar_AtoIndividualSoComOQuorum_RecusaOCriterioEOEncerramento()
    {
        Result<RegraDeDeliberacao?> resultado = MontagemDaRegraDeDeliberacao.Montar(
            RegrasDeDeliberacaoDeTeste.AtoIndividualSoComOQuorum(), "fases[0].bancasRequeridas[1]");

        resultado.Errors.Select(static erro => erro.Field).Should().BeEquivalentTo(
        [
            "fases[0].bancasRequeridas[1].regraDeDeliberacao.criterio",
            "fases[0].bancasRequeridas[1].regraDeDeliberacao.encerramento",
        ]);
        resultado.Errors.Should().OnlyContain(static erro => erro.Error.Code == "Banca.VotacaoDoRecursoIncompleta");
    }

    [Fact(DisplayName = "Integrantes e suplentes ausentes são recusados com o código genérico de campo obrigatório, e o desempate e o quórum, que dependem dos integrantes, não viram outra recusa")]
    public void Montar_SemIntegrantesNemSuplentes_RecusaOsDoisCampos()
    {
        Result<RegraDeDeliberacao?> resultado = MontagemDaRegraDeDeliberacao.Montar(
            RegrasDeDeliberacaoDeTeste.Valida() with { Integrantes = null, Suplentes = null },
            "etapas[0].bancas[1]");

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("etapas[0].bancas[1].regraDeDeliberacao.integrantes", CodigosDeValidacao.Obrigatorio),
            ("etapas[0].bancas[1].regraDeDeliberacao.suplentes", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "Suplentes ausentes acumulam com o critério e o encerramento que faltam, na ordem dos campos")]
    public void Montar_SemSuplentesECriterio_AcumulaAsRecusas()
    {
        Result<RegraDeDeliberacao?> resultado = MontagemDaRegraDeDeliberacao.Montar(
            RegrasDeDeliberacaoDeTeste.ComTresViolacoes() with { Integrantes = 3, Suplentes = null }, "etapas[0].bancas[0]");

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("etapas[0].bancas[0].regraDeDeliberacao.suplentes", CodigosDeValidacao.Obrigatorio),
            ("etapas[0].bancas[0].regraDeDeliberacao.quorum", "Banca.QuorumForaDoIntervalo"),
            ("etapas[0].bancas[0].regraDeDeliberacao.criterio", "Banca.CriterioObrigatorio"),
            ("etapas[0].bancas[0].regraDeDeliberacao.encerramento", "Banca.EncerramentoObrigatorio"));
    }

    [Fact(DisplayName = "Zero suplentes declara nenhum e é aceito")]
    public void Montar_ZeroSuplentes_Aceita()
    {
        Result<RegraDeDeliberacao?> resultado = MontagemDaRegraDeDeliberacao.Montar(
            RegrasDeDeliberacaoDeTeste.Valida() with { Suplentes = 0 }, "bancas[0]");

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Suplentes.Should().Be(0);
    }

    [Theory(DisplayName = "O modo ausente ou nulo é recusado com o código do modo de deliberação, no campo da banca, sem repetir mais nada")]
    [InlineData(false, "bancas[0]")]
    [InlineData(true, "bancas[0]")]
    [InlineData(false, "fases[1].bancasRequeridas[2]")]
    [InlineData(true, "fases[1].bancasRequeridas[2]")]
    public void Montar_ModoAusenteOuNulo_RecusaComOCodigoDoModo(bool nulo, string campoDaBanca)
    {
        RegraDeDeliberacaoInput regra = RegrasDeDeliberacaoDeTeste.SemOModo(nulo);

        Result<RegraDeDeliberacao?> resultado = MontagemDaRegraDeDeliberacao.Montar(regra, campoDaBanca);

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be($"{campoDaBanca}.regraDeDeliberacao.modo");
        recusa.Error.Code.Should().Be(BancaErrorCodes.ModoDeDeliberacaoInvalido);
        recusa.Error.Message.Should().Be("Informe o modo de deliberação.");
    }

    [Fact(DisplayName = "O modo ausente sai junto das demais violações da regra, cada uma no seu campo")]
    public void Montar_ModoAusenteEOutrasViolacoes_SaemJuntos()
    {
        RegraDeDeliberacaoInput regra = CorpoJsonDeTeste.LerSem(RegrasDeDeliberacaoDeTeste.ComTresViolacoes(), "modo");

        Result<RegraDeDeliberacao?> resultado = MontagemDaRegraDeDeliberacao.Montar(regra, "bancas[0]");

        resultado.Errors.Select(static erro => erro.Field).Should().Contain("bancas[0].regraDeDeliberacao.modo")
            .And.Contain("bancas[0].regraDeDeliberacao.integrantes");
    }

    [Fact(DisplayName = "O modo e os integrantes ausentes saem juntos, na ordem dos campos, com o código do modo e o genérico de campo obrigatório")]
    public void Montar_ModoEIntegrantesAusentes_SaemJuntosNaOrdem()
    {
        RegraDeDeliberacaoInput regra = CorpoJsonDeTeste.LerSem(RegrasDeDeliberacaoDeTeste.SemOModo(nulo: false), "integrantes");

        Result<RegraDeDeliberacao?> resultado = MontagemDaRegraDeDeliberacao.Montar(regra, "bancas[0]");

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("bancas[0].regraDeDeliberacao.modo", BancaErrorCodes.ModoDeDeliberacaoInvalido),
            ("bancas[0].regraDeDeliberacao.integrantes", CodigosDeValidacao.Obrigatorio));
    }
}
