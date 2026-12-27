namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.JulgamentosDeRecurso;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DecisoesSucessivasDasNotasTests
{
    private readonly CenarioDaBancaQueJulga _cenario = new();
    private readonly IInscritosDaEdicaoDoEnem _inscritos = Substitute.For<IInscritosDaEdicaoDoEnem>();
    private readonly ILeitorDaEvidenciaDoRetornoDoInep _evidencias = Substitute.For<ILeitorDaEvidenciaDoRetornoDoInep>();
    private readonly IAvaliacoesDaEtapaReader _avaliacoes = Substitute.For<IAvaliacoesDaEtapaReader>();
    private readonly ILeitorDosConflitosDoRetornoDoInep _conflitos = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();

    [Fact]
    public async Task Apurar_DuasDecisoesComContextoRelido_ConservaMelhorNotaDeCadaArea()
    {
        (_, ConfiguracaoPublicada edital, Guid curso) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        PrepararLeitura(curso);
        LeituraDoContextoDasNotas leitor = CriarLeitura(edital);
        ContextoDasNotasDaProposta inicial = await LerAsync(leitor);
        AvaliacaoDaEtapa primeira = Apurar(_cenario.Julgamento, inicial, [Nota(AreaDoEnem.Redacao, 500m)]);
        ResponderAvaliacao(AvaliacaoDaDecisao(primeira));
        ContextoDasNotasDaProposta seguinte = await LerAsync(leitor);
        string outraArea = AreaDoEnem.Todas.First(a => a != AreaDoEnem.Redacao);
        AvaliacaoDaEtapa final = Apurar(AbrirSegundo(), seguinte, [Nota(AreaDoEnem.Redacao, 450m), Nota(outraArea, 600m)]);
        AreaDaAvaliacao[] areas = AvaliacaoDaEtapa.LerAreasDaReapuracao(final.AreasDaReapuracao ?? throw new InvalidOperationException());
        areas.Single(a => a.AreaCodigo == AreaDoEnem.Redacao).Nota.Should().Be(500m);
        areas.Single(a => a.AreaCodigo == outraArea).Nota.Should().Be(600m);
    }

    private JulgamentoDeRecurso AbrirSegundo()
    {
        JulgamentoDeRecurso primeiro = _cenario.Julgamento;
        JulgamentoDeRecurso segundo = JulgamentoDeRecurso.Abrir(primeiro.ProcessoSeletivoId, primeiro.InscricaoId, primeiro.Contestada, primeiro.AbertoEm);
        segundo.Encaminhar(_cenario.Banca.Id, _cenario.VersaoRegente.Id, BancaDeTeste.Dia(1));
        return segundo;
    }

    private void PrepararLeitura(Guid curso)
    {
        _inscritos.ListarEdicoesDaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(["2025"]);
        _inscritos.ListarCursosDaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([curso]);
        _evidencias.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns([new(_cenario.Julgamento.InscricaoId, [EvidenciaDoRetornoDoInep.ComResultado(2025)])]);
        AreaDaAvaliacao[] areas = [.. AreaDoEnem.Todas.Select(a => new AreaDaAvaliacao(a, 400m, SituacaoDaProvaNoEnem.Presente))];
        ResponderAvaliacao(new(_cenario.Julgamento.InscricaoId, curso, "TECNOLOGICA", EdicaoDoEnemDaNota.De("2025"),
            SituacaoDaAvaliacao.Apurada, new(2000m, 5m), areas));
    }

    private void ResponderAvaliacao(AvaliacaoVigente avaliacao) =>
        _avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AvaliacoesDaEtapaLidas([avaliacao], []));

    private LeituraDoContextoDasNotas CriarLeitura(ConfiguracaoPublicada edital)
    {
        ConfiguracaoPublicada configuracao = new(edital.Cronograma,
            new AvaliacaoDeclarada([ConfiguracaoComConsultaAoInepDeTeste.EtapaDaNota()], [], edital.Avaliacao.Classificacao),
            edital.Vagas, edital.Exigencias, edital.Coleta, edital.DivulgacaoETaxa, edital.IdentificadorLegivel);
        IRegistroCodecsEnvelope codec = Substitute.For<IRegistroCodecsEnvelope>();
        EnvelopeReidratado original = new EnvelopeCodec().Reidratar(_cenario.VersaoRegente).ValorEsperado();
        codec.LeAVersao(Arg.Any<string>()).Returns(true);
        codec.Reidratar(_cenario.VersaoRegente).Returns(Result<EnvelopeReidratado>.Success(new(configuracao, original.Dados,
            original.HashDocumento, original.FusoHorario, original.Retificacao, original.Conformidade, original.DadosDeCatalogo)));
        return new(new(_cenario.Processos, codec), _inscritos, _evidencias, new(_avaliacoes, _conflitos));
    }

    private async Task<ContextoDasNotasDaProposta> LerAsync(LeituraDoContextoDasNotas leitor) =>
        (await leitor.LerAsync(_cenario.Julgamento.ProcessoSeletivoId, _cenario.Julgamento.InscricaoId, _cenario.Relogio.GetUtcNow(), default)).ValorEsperado();

    private AvaliacaoDaEtapa Apurar(JulgamentoDeRecurso julgamento, ContextoDasNotasDaProposta contexto, NotaInformadaNaProposta[] notas)
    {
        AtuacaoNoJulgamento presidencia = Atuacao(_cenario.Presidencia.Pessoa);
        Guid proposta = julgamento.Propor(presidencia, new(notas), contexto).ValorEsperado().Id;
        julgamento.Votar(presidencia, proposta, SentidoDoMotivo.Favoravel).IsSuccess.Should().BeTrue();
        julgamento.Votar(Atuacao(_cenario.Integrante.Pessoa), proposta, SentidoDoMotivo.Favoravel).IsSuccess.Should().BeTrue();
        julgamento.Encerrar(presidencia, proposta).IsSuccess.Should().BeTrue();
        MotivoDeDecisaoDoProcesso motivo = _cenario.Motivo(SentidoDoMotivo.Favoravel);
        julgamento.Decidir(presidencia, new(proposta, motivo.MotivoDeDecisaoOrigemId, CenarioDaBancaQueJulga.Justificativa),
            new([motivo], false), CenarioDaBancaQueJulga.JustificativaCifrada).IsSuccess.Should().BeTrue();
        return NotasDaDecisaoDeRecurso.Apurar(julgamento, julgamento.Propostas.Single(), contexto).Avaliacoes.Single();
    }

    private AtuacaoNoJulgamento Atuacao(PessoaDaBanca pessoa) => new(
        new(pessoa, _cenario.Banca.LugaresNoDia(2), JulgamentoDecididoDeTeste.Regra(), BancaDeTeste.Dia(2)),
        new(CenarioDaBancaQueJulga.FimDoPrazo, 0));

    private static NotaInformadaNaProposta Nota(string area, decimal nota) => new("2025", area, nota, SituacaoDaProvaNoEnem.Presente);

    private static AvaliacaoVigente AvaliacaoDaDecisao(AvaliacaoDaEtapa avaliacao) => new(avaliacao.InscricaoId, avaliacao.OfertaCursoId,
        avaliacao.GrupoAreaEnemCodigo, EdicaoDoEnemDaNota.De("2025"), avaliacao.Situacao,
        new(avaliacao.SomaPonderada ?? throw new InvalidOperationException(), avaliacao.SomaDosPesos ?? throw new InvalidOperationException()),
        AvaliacaoDaEtapa.LerAreasDaReapuracao(avaliacao.AreasDaReapuracao ?? throw new InvalidOperationException()), true);
}
