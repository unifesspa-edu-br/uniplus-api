namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class NotasDaPropostaTests
{
    private readonly JulgamentoDeTeste _teste = new(tipo: TipoMotivoDeDecisao.Classificacao);
    private static readonly EdicaoDoEnemDaNota Edicao = EdicaoDoEnemDaNota.De("2025");

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Propor_NotaVaziaSemEtapa_RecusaCamposEImpedimento(string? edicao)
    {
        ContextoDasNotasDaProposta contexto = new([], []) { Impedimento = new(JulgamentoDeRecursoErrorCodes.PropostaNaoAceitaNota, "Este processo não usa a nota do ENEM.") };
        Result<PropostaDoJulgamento> resultado = _teste.Julgamento.Propor(_teste.Atuacao(_teste.Presidencia), new([new(edicao, null, null, null)]), contexto);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("notas", JulgamentoDeRecursoErrorCodes.PropostaNaoAceitaNota), ("notas[0].edicaoCodigo", JulgamentoDeRecursoErrorCodes.NotaDeEdicaoNaoIndicada),
            ("notas[0].areaCodigo", JulgamentoDeRecursoErrorCodes.NotaDeAreaInvalida), ("notas[0].nota", JulgamentoDeRecursoErrorCodes.NotaInvalida),
            ("notas[0].situacao", JulgamentoDeRecursoErrorCodes.NotaComSituacaoInvalida));
    }

    [Fact]
    public void Propor_NotaVazia_RecusaCadaCampoNaPosicao()
    {
        Result<PropostaDoJulgamento> resultado = _teste.Julgamento.Propor(_teste.Atuacao(_teste.Presidencia),
            new([Nota(), new(null, null, null, null)]), Contexto());
        resultado.Errors.Select(e => e.Field).Should().Contain(
            ["notas[1].edicaoCodigo", "notas[1].areaCodigo", "notas[1].nota", "notas[1].situacao"]);
    }

    [Fact]
    public void Propor_CincoAreasSemAvaliacao_GuardaEMelhora()
    {
        NotaInformadaNaProposta[] notas = [.. AreaDoEnem.Todas.Select(a => new NotaInformadaNaProposta("2025", a, 500.1234m, SituacaoDaProvaNoEnem.Presente))];
        PesoDaArea[] pesos = [.. AreaDoEnem.Todas.Select(a => new PesoDaArea(a, 1m))];
        ContextoDasNotasDaProposta contexto = new([Edicao], [new(Edicao, null, null, pesos, false)]);
        Result<PropostaDoJulgamento> resultado = _teste.Julgamento.Propor(_teste.Atuacao(_teste.Presidencia), new(notas), contexto);
        resultado.Value!.Notas.Should().HaveCount(5);
        resultado.Value.ItemMelhora.Should().BeTrue();
    }

    [Fact]
    public void Propor_SemAvaliacaoEComMenosDeCincoAreas_Recusa()
    {
        Result<PropostaDoJulgamento> resultado = _teste.Julgamento.Propor(_teste.Atuacao(_teste.Presidencia), new([Nota()]), Contexto());
        resultado.Errors.Select(e => e.Error.Code).Should().Contain(JulgamentoDeRecursoErrorCodes.AvaliacaoSemCincoAreas);
    }

    [Fact]
    public void Propor_EdicaoEliminadaEAreaInvalida_ReuneRecusas()
    {
        Result<PropostaDoJulgamento> resultado = _teste.Julgamento.Propor(_teste.Atuacao(_teste.Presidencia), new([Nota() with { AreaCodigo = "X" }]), Contexto(true));
        resultado.Errors.Select(e => e.Error.Code).Should().Contain(JulgamentoDeRecursoErrorCodes.NotaDeAreaInvalida)
            .And.Contain(JulgamentoDeRecursoErrorCodes.LinhasEliminadasNoCurso);
    }

    [Fact]
    public void Propor_LinhasEliminadasEmUmCurso_AceitaEMelhoraNoOutro()
    {
        PesoDaArea[] pesos = [.. AreaDoEnem.Todas.Select(a => new PesoDaArea(a, 1m))];
        ContextoDasNotasDaProposta contexto = new([Edicao], [new(Edicao, null, null, pesos, true), new(Edicao, null, null, pesos, false)]);
        NotaInformadaNaProposta[] notas = [.. AreaDoEnem.Todas.Select(a => new NotaInformadaNaProposta("2025", a, 500m, SituacaoDaProvaNoEnem.Presente))];
        Result<PropostaDoJulgamento> resultado = _teste.Julgamento.Propor(_teste.Atuacao(_teste.Presidencia), new(notas), contexto);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.ItemMelhora.Should().BeTrue();
    }

    [Fact]
    public void Propor_LinhasEliminadasNosDoisCursos_RecusaUmaVez()
    {
        ContextoDasNotasDaProposta contexto = new([Edicao], [new(Edicao, null, null, [], true), new(Edicao, null, null, [], true)]);
        Result<PropostaDoJulgamento> resultado = _teste.Julgamento.Propor(_teste.Atuacao(_teste.Presidencia), new([Nota()]), contexto);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(JulgamentoDeRecursoErrorCodes.LinhasEliminadasNoCurso);
    }

    [Fact]
    public void Propor_SoCursoEliminadoTeriaMudanca_NaoMelhora()
    {
        AreaDaAvaliacao[] areas = [.. AreaDoEnem.Todas.Select(a => new AreaDaAvaliacao(a, 600m, SituacaoDaProvaNoEnem.Presente))];
        AvaliacaoVigente vigente = new(Guid.Empty, Guid.Empty, "GRUPO", Edicao, SituacaoDaAvaliacao.Apurada, new MediaPonderada(3000m, 5m), areas);
        ContextoDasNotasDaProposta contexto = new([Edicao], [new(Edicao, null, null, [], true), new(Edicao, vigente, vigente, [], false)]);
        Result<PropostaDoJulgamento> resultado = _teste.Julgamento.Propor(_teste.Atuacao(_teste.Presidencia), new([Nota()]), contexto);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.ItemMelhora.Should().BeFalse();
    }

    [Fact]
    public void Propor_ValorComCincoCasas_Recusa()
    {
        Result<PropostaDoJulgamento> resultado = _teste.Julgamento.Propor(_teste.Atuacao(_teste.Presidencia), new([Nota() with { Nota = 1.12345m }]), Contexto());
        resultado.Errors.Select(e => e.Error.Code).Should().Contain(JulgamentoDeRecursoErrorCodes.NotaInvalida);
    }

    [Fact]
    public void Propor_TipoSemClassificacao_Recusa()
    {
        JulgamentoDeTeste teste = new();
        Result<PropostaDoJulgamento> resultado = teste.Julgamento.Propor(teste.Atuacao(teste.Presidencia), new([Nota()]), Contexto());
        resultado.Errors.Select(e => e.Error.Code).Should().Contain(JulgamentoDeRecursoErrorCodes.PropostaNaoAceitaNota);
    }

    private static NotaInformadaNaProposta Nota() => new("2025", AreaDoEnem.Redacao, 500m, SituacaoDaProvaNoEnem.Presente);
    private static ContextoDasNotasDaProposta Contexto(bool eliminadas = false) => new([Edicao], [new(Edicao, null, null, [], eliminadas)]);
}
