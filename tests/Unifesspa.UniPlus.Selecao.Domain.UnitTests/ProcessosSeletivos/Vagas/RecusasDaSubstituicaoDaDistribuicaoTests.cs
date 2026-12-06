namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoProcessoSeletivoEmRascunho;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O que vale entre as ofertas do processo, sem consultar a configuração declarada: o processo tem
/// ofertas, cada curso aparece uma vez, a mesma modalidade tem a mesma ação quando indeferida e a mesma
/// regra de aplicabilidade em todas as ofertas, e o número de opções de curso cabe nas ofertas. Todas
/// as recusas se acumulam (ADR-0125), nessa ordem.
/// </summary>
public sealed class RecusasDaSubstituicaoDaDistribuicaoTests
{
    private static ModalidadeSelecionada Modalidade(
        string codigo, NaturezaLegalModalidade natureza = NaturezaLegalModalidade.AcaoAfirmativa, string? acaoQuandoIndeferido = null) =>
        ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(codigo, natureza, ComposicaoVagasModalidade.SuplementarAoTotal) with { RegraRemanejamento = natureza == NaturezaLegalModalidade.CotaReservada ? RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento : null, AcaoQuandoIndeferido = acaoQuandoIndeferido, BaseLegal = "base legal" }, 1).Value!;

    private static ConfiguracaoDistribuicaoVagas Oferta(Guid cursoId, params ModalidadeSelecionada[] modalidades)
    {
        Result<ConfiguracaoDistribuicaoVagas> resultado = ConfiguracaoDistribuicaoVagas.Criar(cursoId,
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 10, PercentualDaReservaLegal = 1m,
                RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), "v1", new string('a', 64)),
                Modalidades = [.. modalidades, Ampla()] },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina });
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(static erro => erro.Error.Message)));
        return resultado.Value!;
    }

    private static ModalidadeSelecionada Ampla() => ModalidadeSelecionada.Criar(
        ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas)
            with { BaseLegal = "base legal" }, 9).Value!;

    private static Result Conferir(IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas, int? opcoesDeCurso = null)
    {
        ProcessoSeletivo processo = NovoProcesso();
        if (opcoesDeCurso is { } numero) processo.DefinirOpcoesDeCurso(new(numero, false)).IsSuccess.Should().BeTrue();
        return processo.DefinirDistribuicaoVagas(ofertas, DadosDeModalidadeDeTeste.DoCatalogo);
    }

    private static IReadOnlyList<string> Causas(IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas, int? opcoesDeCurso = null) =>
        [.. Conferir(ofertas, opcoesDeCurso).Errors.Select(static recusa => recusa.Error.Code)];

    [Fact(DisplayName = "Duas ofertas de cursos diferentes, com as mesmas modalidades iguais, passam sem recusa")]
    public void OfertasCoerentes_SemRecusa() =>
        Causas([Oferta(Guid.CreateVersion7(), Modalidade("IND")), Oferta(Guid.CreateVersion7(), Modalidade("IND"))], opcoesDeCurso: 2)
            .Should().BeEmpty();

    [Fact(DisplayName = "O processo sem oferta nenhuma é recusado, sem campo")]
    public void SemOfertas_Recusa()
    {
        IReadOnlyList<FieldError> recusas = Conferir([]).Errors;

        recusas.Should().ContainSingle().Which.Should().Match<FieldError>(
            recusa => recusa.Field == null && recusa.Error.Code == DistribuicaoDeVagasErrorCodes.DistribuicaoVaziaNoProcesso);
    }

    [Fact(DisplayName = "O curso com duas distribuições no processo é recusado")]
    public void CursoRepetido_Recusa()
    {
        Guid curso = Guid.CreateVersion7();

        Causas([Oferta(curso, Modalidade("IND")), Oferta(curso, Modalidade("IND"))])
            .Should().Equal(DistribuicaoDeVagasErrorCodes.OfertaDeCursoDuplicada);
    }

    [Fact(DisplayName = "A mesma modalidade com ações divergentes quando indeferida em ofertas distintas é recusada")]
    public void AcaoQuandoIndeferidoDivergente_Recusa() =>
        Causas(
            [
                Oferta(Guid.CreateVersion7(), Modalidade("IND", acaoQuandoIndeferido: "RETIRA_A_MODALIDADE")),
                Oferta(Guid.CreateVersion7(), Modalidade("IND", acaoQuandoIndeferido: null)),
            ]).Should().Equal(DistribuicaoDeVagasErrorCodes.AcaoQuandoIndeferidoDivergente);

    [Fact(DisplayName = "A mesma modalidade com regras de aplicabilidade diferentes em ofertas distintas é recusada")]
    public void RegraDeAplicabilidadeDivergente_Recusa() =>
        Causas(
            [
                Oferta(Guid.CreateVersion7(), Modalidade("IND", NaturezaLegalModalidade.AcaoAfirmativa)),
                Oferta(Guid.CreateVersion7(), Modalidade("IND", NaturezaLegalModalidade.Ampla)),
            ]).Should().Equal(ProcessoSeletivoErrorCodes.RegraDeAplicabilidadeDivergente);

    [Theory(DisplayName = "As duas opções de curso com uma oferta só são recusadas; com duas ou mais, aceitas")]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void OpcoesDeCurso_AcimaDasOfertas(int ofertas, bool recusa)
    {
        ConfiguracaoDistribuicaoVagas[] distribuicao =
            [.. Enumerable.Range(0, ofertas).Select(static _ => Oferta(Guid.CreateVersion7(), Modalidade("IND")))];

        Causas(distribuicao, opcoesDeCurso: 2).Should().Equal(recusa ? [ProcessoSeletivoErrorCodes.OpcoesDeCursoAcimaDasOfertas] : []);
    }

    [Fact(DisplayName = "Uma opção de curso, ou nenhuma declarada, cabe em qualquer número de ofertas")]
    public void OpcoesDeCurso_NaoDeclaradasOuUma_Cabem()
    {
        ConfiguracaoDistribuicaoVagas[] umaOferta = [Oferta(Guid.CreateVersion7(), Modalidade("IND"))];

        Causas(umaOferta, opcoesDeCurso: 1).Should().BeEmpty();
        Causas(umaOferta, opcoesDeCurso: null).Should().BeEmpty();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void DistribuicaoVazia_ComOpcoes_RecusaSomenteDistribuicao(int opcoes)
    {
        Result resultado = Conferir([], opcoes);

        resultado.Errors.Select(static erro => (erro.Error.Code, erro.Field)).Should().Equal(
            (DistribuicaoDeVagasErrorCodes.DistribuicaoVaziaNoProcesso, null));
    }

    [Fact]
    public void DistribuicaoVazia_SemOutrosProblemas_MantemMensagem()
    {
        FieldError recusa = Conferir([]).Errors.Should().ContainSingle().Which;

        recusa.Error.Code.Should().Be(DistribuicaoDeVagasErrorCodes.DistribuicaoVaziaNoProcesso);
        recusa.Error.Message.Should().Be("O processo deve ter ao menos uma distribuição de vagas configurada.");
        recusa.Field.Should().BeNull();
    }

    [Fact(DisplayName = "As recusas se acumulam, uma por causa, na ordem das conferências")]
    public void Recusas_Acumulam_NaOrdemDasConferencias()
    {
        Guid curso = Guid.CreateVersion7();

        Result resultado = Conferir(
            [Oferta(curso, Modalidade("IND", NaturezaLegalModalidade.AcaoAfirmativa, "RETIRA_A_MODALIDADE")),
             Oferta(curso, Modalidade("IND", NaturezaLegalModalidade.Ampla))]);

        resultado.Errors.Select(static erro => (erro.Error.Code, erro.Field)).Should().Equal(
            (DistribuicaoDeVagasErrorCodes.OfertaDeCursoDuplicada, null),
            (DistribuicaoDeVagasErrorCodes.AcaoQuandoIndeferidoDivergente, null),
            (ProcessoSeletivoErrorCodes.RegraDeAplicabilidadeDivergente, null));
    }
}
