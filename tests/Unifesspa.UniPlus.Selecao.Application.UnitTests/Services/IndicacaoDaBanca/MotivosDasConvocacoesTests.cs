namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class MotivosDasConvocacoesTests
{
    private readonly CenarioDaIndicacao _cenario = new();

    [Fact]
    public async Task Listar_AnaliseSemEntrevista_DevolveListasVazias()
    {
        BancaDaEtapa banca = _cenario.Banca("documentos", TipoDeBanca.AnaliseDocumental, "LB_PPI");
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, banca));
        _cenario.QueEnviou("LB_PPI");
        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(banca.Id)).Value!;
        pagina.Itens.Should().ContainSingle().Which.MotivosDaEsperaPorEntrevista.Should().BeEmpty();
        pagina.Itens[0].MotivosParaRemarcarEntrevista.Should().BeEmpty();
        await _cenario.Sessoes.DidNotReceiveWithAnyArgs().LerAsync(default, default!, default, default);
    }

    [Fact]
    public async Task Listar_EntrevistaManual_NaoApuraMotivoDeEspera()
    {
        BancaDaEtapa banca = Entrevista();
        _cenario.QueEnviou("LB_PPI");
        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(banca.Id)).Value!;
        pagina.Itens.Should().ContainSingle().Which.MotivosDaEsperaPorEntrevista.Should().BeEmpty();
        await _cenario.Trabalho.DidNotReceiveWithAnyArgs().ObterAsync(default!, default);
    }

    [Fact]
    public async Task Listar_PessoasNaMesmaChamada_LeTrabalhoUmaVez()
    {
        BancaDaEtapa banca = Entrevista();
        _cenario.ComModo(FormaDeEncaminhamento.Automatica);
        _cenario.QueEnviou("LB_PPI");
        _cenario.QueEnviou("LB_PPI");
        _cenario.Trabalho.ObterAsync(Arg.Any<PedidoDoTrabalhoDasBancas>(), Arg.Any<CancellationToken>())
            .Returns(new TrabalhoDasBancas(null, new Dictionary<Guid, IReadOnlyList<PeriodoDeTrabalho>>()));
        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(banca.Id)).Value!;
        pagina.Itens.Should().HaveCount(2).And.OnlyContain(static item => item.MotivosDaEsperaPorEntrevista.Count > 0);
        await _cenario.Trabalho.Received(1).ObterAsync(Arg.Any<PedidoDoTrabalhoDasBancas>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false, false, "SEM_DURACAO_NA_ANALISE")]
    [InlineData(true, false, "SEM_HORARIO_LIVRE")]
    [InlineData(true, true, "SEM_BANCA_COMPLETA", "SEM_HORARIO_LIVRE")]
    [InlineData(false, true, "SEM_DURACAO_NA_ANALISE", "SEM_BANCA_COMPLETA")]
    public async Task Listar_EntrevistaAutomatica_InformaMotivosDaEspera(bool comDuracao, bool incompleta, params string[] esperados)
    {
        BancaDaEtapa banca = Entrevista();
        _cenario.ComModo(FormaDeEncaminhamento.Automatica);
        if (incompleta) _cenario.SemComposicao(banca);
        _cenario.QueEnviou("LB_PPI");
        _cenario.Trabalho.ObterAsync(Arg.Any<PedidoDoTrabalhoDasBancas>(), Arg.Any<CancellationToken>())
            .Returns(new TrabalhoDasBancas(comDuracao ? TimeSpan.FromMinutes(30) : null, new Dictionary<Guid, IReadOnlyList<PeriodoDeTrabalho>>()));
        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(banca.Id)).Value!;
        pagina.Itens.Should().ContainSingle().Which.MotivosDaEsperaPorEntrevista.Select(static motivo => motivo.Codigo).Should().Equal(esperados);
    }

    [Fact]
    public async Task Listar_ChamadasComPrazosDiferentes_ApuraCadaUma()
    {
        BancaDaEtapa banca = Entrevista();
        _cenario.ComModo(FormaDeEncaminhamento.Automatica);
        Guid primeira = _cenario.QueEnviou("LB_PPI").Id;
        _cenario.PublicarChamada(fimDoEnvio: CenarioDaIndicacao.Agora.AddDays(20));
        Guid segunda = _cenario.QueEnviou("LB_PPI").Id;
        ComHorario(banca);
        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(banca.Id)).Value!;
        pagina.Itens.Single(item => item.ConvocacaoId == primeira).MotivosDaEsperaPorEntrevista.Should().BeEmpty();
        pagina.Itens.Single(item => item.ConvocacaoId == segunda).MotivosDaEsperaPorEntrevista.Select(static motivo => motivo.Codigo)
            .Should().Equal("SEM_HORARIO_LIVRE");
        await _cenario.Trabalho.Received(1).ObterAsync(Arg.Is<PedidoDoTrabalhoDasBancas>(p => p.NumeroDaChamada == 1), Arg.Any<CancellationToken>());
        await _cenario.Trabalho.Received(1).ObterAsync(Arg.Is<PedidoDoTrabalhoDasBancas>(p => p.NumeroDaChamada == 2), Arg.Any<CancellationToken>());
    }

    private void ComHorario(BancaDaEtapa banca)
    {
        Dictionary<Guid, IReadOnlyList<PeriodoDeTrabalho>> periodos = new()
        {
            [banca.Id] = [new(CenarioDaIndicacao.Agora.AddDays(7), CenarioDaIndicacao.Agora.AddDays(8))],
        };
        _cenario.Trabalho.ObterAsync(Arg.Any<PedidoDoTrabalhoDasBancas>(), Arg.Any<CancellationToken>())
            .Returns(new TrabalhoDasBancas(TimeSpan.FromMinutes(30), periodos));
    }

    [Theory]
    [InlineData(true, false, "BANCA_INCOMPLETA")]
    [InlineData(false, true, "ENVIO_PRORROGADO")]
    [InlineData(true, true, "BANCA_INCOMPLETA", "ENVIO_PRORROGADO")]
    public async Task Listar_SessaoFutura_InformaMotivosParaRemarcar(bool incompleta, bool prorrogado, params string[] esperados)
    {
        BancaDaEtapa banca = Entrevista();
        _cenario.PublicarChamada(fimDoEnvio: CenarioDaIndicacao.Agora.AddDays(prorrogado ? 5 : -1));
        ConvocacaoView pessoa = _cenario.QueEnviou("LB_PPI");
        (await _cenario.IndicarAsync(banca.Id, banca.Id, pessoa.Id)).IsSuccess.Should().BeTrue();
        if (incompleta) _cenario.SemComposicao(banca);
        _cenario.Sessoes.LerAsync(default, default!, default, default).ReturnsForAnyArgs([new SessaoDaConvocacao(pessoa.Id, Sessao(banca, pessoa))]);
        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(banca.Id)).Value!;
        pagina.Itens.Should().ContainSingle().Which.MotivosParaRemarcarEntrevista.Select(static motivo => motivo.Codigo).Should().Equal(esperados);
    }

    [Theory]
    [InlineData(FormaDeEncaminhamento.Manual)]
    [InlineData(FormaDeEncaminhamento.Automatica)]
    public async Task Listar_AnaliseComVideoEPresencial_InformaSoOsMotivosParaRemarcar(FormaDeEncaminhamento forma)
    {
        BancaDaEtapa video = BancaPorVideo();
        BancaDaEtapa presencial = _cenario.Banca("presencial", TipoDeBanca.Entrevista, "LB_PPI");
        presencial.DeclararSessaoELiberacao(SessaoDaBanca.Criar("PRESENCIAL", "Sala", null, "banca").Value!, null);
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, video, presencial));
        _cenario.PublicarChamada(fimDoEnvio: CenarioDaIndicacao.Agora.AddDays(-1));
        ConvocacaoView marcada = _cenario.QueEnviou("LB_PPI");
        ConvocacaoView emEspera = _cenario.QueEnviou("LB_PPI");
        (await _cenario.IndicarAsync(video.Id, video.Id, marcada.Id)).IsSuccess.Should().BeTrue();
        _cenario.ComModo(forma);
        _cenario.SemComposicao(video);
        _cenario.Sessoes.LerAsync(default, default!, default, default).ReturnsForAnyArgs([new SessaoDaConvocacao(marcada.Id, Sessao(video, marcada))]);
        PaginaDeConvocacoesDaAnalise pagina = (await _cenario.ListarAsync(video.Id)).Value!;
        pagina.Itens.Single(item => item.ConvocacaoId == marcada.Id).MotivosParaRemarcarEntrevista.Select(static motivo => motivo.Codigo)
            .Should().Equal("BANCA_INCOMPLETA");
        pagina.Itens.Single(item => item.ConvocacaoId == emEspera.Id).MotivosDaEsperaPorEntrevista.Should().BeEmpty();
    }

    private static SessaoAgendada Sessao(BancaDaEtapa banca, ConvocacaoView pessoa)
    {
        DateTimeOffset inicio = CenarioDaIndicacao.Agora.AddDays(2);
        PrimeiroDiaPermitido dia = PrimeiroDiaPermitido.DepoisDoEnvio(CenarioDaIndicacao.Agora.AddDays(-1), TimeZoneInfo.FindSystemTimeZoneById(FusoInstitucional.ZoneId));
        AvaliacaoNaAgenda avaliacao = new(Guid.NewGuid(), pessoa.Id, banca.Id, pessoa.ChamadaId, null);
        AgendamentoConferido conferido = SessaoAgendada.ConferirAgendamento(new(pessoa.ProcessoSeletivoId, banca.Id, pessoa.ChamadaId),
            new(new(inicio, inicio.AddMinutes(30)), null), new([new(pessoa.Id, null)], false), [avaliacao],
            new(pessoa.VersaoConfiguracaoId, FormaDaSessao.Videoconferencia, dia,
                new(new(banca.Id, TitularesDeTeste.Tres(banca.Id, CenarioDaIndicacao.Agora), []), null)), [], CenarioDaIndicacao.Agora).Value!;
        return SessaoAgendada.Agendar(conferido, null, new PessoaDaBanca("emissor", "conta")).Sessao;
    }

    private BancaDaEtapa Entrevista()
    {
        BancaDaEtapa banca = BancaPorVideo();
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, banca));
        return banca;
    }

    private BancaDaEtapa BancaPorVideo()
    {
        BancaDaEtapa banca = _cenario.Banca("entrevista", TipoDeBanca.Entrevista, "LB_PPI");
        banca.DeclararSessaoELiberacao(SessaoDaBanca.Criar("VIDEOCONFERENCIA", null, "https://salas.example.org/banca", "banca").Value!, null);
        return banca;
    }
}
