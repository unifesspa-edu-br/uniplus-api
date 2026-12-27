namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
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
    public void Apurar_DuasDecisoesFavoraveis_ConservaMelhorNotaDeCadaArea()
    {
        ContextoDasNotasDaProposta contexto = ContextoComNotaInicial();
        JulgamentoDeRecurso primeiro = Decidir(_teste.Julgamento, contexto, [Nota()]);
        AvaliacaoDaEtapa apurada = NotasDaDecisaoDeRecurso.Apurar(primeiro, primeiro.Propostas[0], contexto).Avaliacoes.Single();
        AvaliacaoVigente vigente = AvaliacaoDaDecisao(apurada);
        ContextoDasNotasDaProposta seguinte = contexto with { Avaliacoes = [contexto.Avaliacoes[0] with { Preliminar = vigente, Vigente = vigente }] };
        JulgamentoDeRecurso segundo = JulgamentoDeRecurso.Abrir(primeiro.ProcessoSeletivoId, primeiro.InscricaoId, primeiro.Contestada, primeiro.AbertoEm);
        segundo.Encaminhar(_teste.Banca.Id, Guid.NewGuid(), BancaDeTeste.Dia(1));
        Decidir(segundo, seguinte, [Nota() with { Nota = 450m }, new("2025", AreaDoEnem.Todas.First(a => a != AreaDoEnem.Redacao), 600m, SituacaoDaProvaNoEnem.Presente)]);
        AvaliacaoDaEtapa final = NotasDaDecisaoDeRecurso.Apurar(segundo, segundo.Propostas[0], seguinte).Avaliacoes.Single();
        AreaDaAvaliacao[] areas = AvaliacaoDaEtapa.LerAreasDaReapuracao(final.AreasDaReapuracao ?? throw new InvalidOperationException());
        areas.Single(a => a.AreaCodigo == AreaDoEnem.Redacao).Nota.Should().Be(500m);
        areas.Single(a => a.AreaCodigo != AreaDoEnem.Redacao && a.Nota == 600m).Nota.Should().Be(600m);
    }

    private ContextoDasNotasDaProposta ContextoComNotaInicial()
    {
        Guid curso = Guid.NewGuid();
        AreaDaAvaliacao[] areas = [.. AreaDoEnem.Todas.Select(a => new AreaDaAvaliacao(a, 400m, SituacaoDaProvaNoEnem.Presente))];
        AvaliacaoVigente inicial = new(_teste.Julgamento.InscricaoId, curso, "GRUPO", Edicao, SituacaoDaAvaliacao.Apurada, new(2000m, 5m), areas);
        PesoDaArea[] pesos = [.. AreaDoEnem.Todas.Select(a => new PesoDaArea(a, 1m))];
        return new([Edicao], [new(Edicao, curso, "GRUPO", inicial, inicial, pesos, false)]) { EtapaProcessoId = Guid.NewGuid() };
    }

    private JulgamentoDeRecurso Decidir(JulgamentoDeRecurso julgamento, ContextoDasNotasDaProposta contexto, NotaInformadaNaProposta[] notas)
    {
        julgamento.Propor(_teste.Atuacao(_teste.Presidencia), new(notas), contexto).IsSuccess.Should().BeTrue();
        julgamento.Votar(_teste.Atuacao(_teste.Presidencia, 2), julgamento.PropostaAtual?.Id ?? Guid.Empty, SentidoDoMotivo.Favoravel);
        julgamento.Votar(_teste.Atuacao(_teste.Integrante, 2), julgamento.PropostaAtual?.Id ?? Guid.Empty, SentidoDoMotivo.Favoravel);
        julgamento.Encerrar(_teste.Atuacao(_teste.Presidencia, 2), julgamento.PropostaAtual?.Id ?? Guid.Empty);
        MotivoDeDecisaoDoProcesso motivo = _teste.Motivo(SentidoDoMotivo.Favoravel);
        julgamento.Decidir(_teste.Atuacao(_teste.Presidencia, 2), new(julgamento.PropostaAtual?.Id ?? Guid.Empty, motivo.MotivoDeDecisaoOrigemId, JulgamentoDeTeste.Justificativa), new([motivo], false), JulgamentoDeTeste.JustificativaCifrada).IsSuccess.Should().BeTrue();
        return julgamento;
    }

    private static AvaliacaoVigente AvaliacaoDaDecisao(AvaliacaoDaEtapa avaliacao) => new(avaliacao.InscricaoId, avaliacao.OfertaCursoId,
        avaliacao.GrupoAreaEnemCodigo, Edicao, avaliacao.Situacao,
        new(avaliacao.SomaPonderada ?? throw new InvalidOperationException(), avaliacao.SomaDosPesos ?? throw new InvalidOperationException()),
        AvaliacaoDaEtapa.LerAreasDaReapuracao(avaliacao.AreasDaReapuracao ?? throw new InvalidOperationException()), true);

    [Fact]
    public void Propor_CincoAreasSemAvaliacao_GuardaEMelhora()
    {
        NotaInformadaNaProposta[] notas = [.. AreaDoEnem.Todas.Select(a => new NotaInformadaNaProposta("2025", a, 500.1234m, SituacaoDaProvaNoEnem.Presente))];
        PesoDaArea[] pesos = [.. AreaDoEnem.Todas.Select(a => new PesoDaArea(a, 1m))];
        ContextoDasNotasDaProposta contexto = new([Edicao], [new(Edicao, Guid.NewGuid(), "GRUPO", null, null, pesos, false)]);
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
        ContextoDasNotasDaProposta contexto = new([Edicao], [new(Edicao, Guid.NewGuid(), "GRUPO", null, null, pesos, true), new(Edicao, Guid.NewGuid(), "GRUPO", null, null, pesos, false)]);
        NotaInformadaNaProposta[] notas = [.. AreaDoEnem.Todas.Select(a => new NotaInformadaNaProposta("2025", a, 500m, SituacaoDaProvaNoEnem.Presente))];
        Result<PropostaDoJulgamento> resultado = _teste.Julgamento.Propor(_teste.Atuacao(_teste.Presidencia), new(notas), contexto);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.ItemMelhora.Should().BeTrue();
    }

    [Fact]
    public void Propor_LinhasEliminadasNosDoisCursos_RecusaUmaVez()
    {
        ContextoDasNotasDaProposta contexto = new([Edicao], [new(Edicao, Guid.NewGuid(), "GRUPO", null, null, [], true), new(Edicao, Guid.NewGuid(), "GRUPO", null, null, [], true)]);
        Result<PropostaDoJulgamento> resultado = _teste.Julgamento.Propor(_teste.Atuacao(_teste.Presidencia), new([Nota()]), contexto);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(JulgamentoDeRecursoErrorCodes.LinhasEliminadasNoCurso);
    }

    [Fact]
    public void Propor_SoCursoEliminadoTeriaMudanca_NaoMelhora()
    {
        AreaDaAvaliacao[] areas = [.. AreaDoEnem.Todas.Select(a => new AreaDaAvaliacao(a, 600m, SituacaoDaProvaNoEnem.Presente))];
        AvaliacaoVigente vigente = new(Guid.Empty, Guid.Empty, "GRUPO", Edicao, SituacaoDaAvaliacao.Apurada, new MediaPonderada(3000m, 5m), areas);
        ContextoDasNotasDaProposta contexto = new([Edicao], [new(Edicao, Guid.NewGuid(), "GRUPO", null, null, [], true), new(Edicao, vigente.OfertaCursoId, vigente.GrupoAreaEnemCodigo, vigente, vigente, [], false)]);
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
    private static ContextoDasNotasDaProposta Contexto(bool eliminadas = false) => new([Edicao], [new(Edicao, Guid.NewGuid(), "GRUPO", null, null, [], eliminadas)]);
}
