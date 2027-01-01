namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;

using NSubstitute;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

internal sealed class CenarioDaMarcacaoDasEntrevistas
{
    internal static readonly DateTimeOffset Agora = CenarioDaIndicacao.Agora;
    internal static readonly DateTimeOffset Inicio = Agora.AddDays(7);
    internal CenarioDaIndicacao Indicacao { get; } = new();
    internal IAgendaDasBancasRepository Agenda { get; } = Substitute.For<IAgendaDasBancasRepository>();
    internal ITrabalhoDasBancasReader Trabalho { get; } = Substitute.For<ITrabalhoDasBancasReader>();
    internal List<SessaoAgendada> Sessoes { get; } = [];
    internal List<ParticipanteDaSessao> Participantes { get; } = [];
    internal List<ConvocacaoView> Pessoas { get; } = [];
    internal BancaDaEtapa Declarada { get; private set; } = null!;
    internal AnaliseDevida Analise { get; private set; } = null!;

    internal async Task PrepararAsync(int quantidade, bool cadastrarOutra = false)
    {
        Declarada = Indicacao.Banca("entrevista", TipoDeBanca.Entrevista, "LB_PPI");
        Declarada.DeclararSessaoELiberacao(SessaoDaBanca.Criar("VIDEOCONFERENCIA", null, "https://salas.example.org/banca", "banca").Value!, null);
        Indicacao.ComEtapas(CenarioDaIndicacao.Etapa(1, Declarada));
        if (cadastrarOutra) Indicacao.Cadastrar(Declarada);
        for (int indice = 0; indice < quantidade; indice++) AdicionarPessoa(indice);
        ConfiguracaoVigente versao = (await Indicacao.Dados.Configuracoes.LerDaVersaoAsync(
            Indicacao.ProcessoId, Pessoas[0].VersaoConfiguracaoId, CancellationToken.None)).Value!;
        Analise = AnalisesDaChamada.Na(versao, Pessoas[0].FaseChave).Com(Declarada.Id)!.ComoDevida();
        Agenda.When(a => a.Adicionar(Arg.Any<SessaoAgendada>(), Arg.Any<IReadOnlyCollection<ParticipanteDaSessao>>()))
            .Do(c =>
            {
                Sessoes.Add(c.Arg<SessaoAgendada>());
                Participantes.AddRange(c.Arg<IReadOnlyCollection<ParticipanteDaSessao>>());
            });
    }

    internal void Periodos(TimeSpan? duracao, DateTimeOffset fim)
    {
        Dictionary<Guid, IReadOnlyList<PeriodoDeTrabalho>> periodos = Analise.Bancas.ToDictionary(
            static b => b.Id, _ => (IReadOnlyList<PeriodoDeTrabalho>)[new(Inicio, fim)]);
        Trabalho.ObterAsync(Arg.Any<PedidoDoTrabalhoDasBancas>(), Arg.Any<CancellationToken>()).Returns(new TrabalhoDasBancas(duracao, periodos));
    }

    internal Task<ResultadoDaMarcacaoDasEntrevistas> MarcarAsync()
    {
        LeituraDosConvocadosNaIndicacao convocados = new(Indicacao.Convocacoes, Indicacao.Preenchimentos, Indicacao.Encaminhamentos,
            new(Indicacao.Dados.Inscricoes, Indicacao.Dados.Resolucao()));
        LeituraDaEsperaPorEntrevista espera = new(Indicacao.Convocacoes, Indicacao.Dados.Configuracoes, convocados, Indicacao.Encaminhamentos);
        LeituraDaMarcacaoDasEntrevistas leitura = new(espera, Trabalho, new(Indicacao.Composicoes, Indicacao.Cadastros), Agenda, Indicacao.Encaminhamentos);
        LeituraDasRegrasDaChamada regras = new(Agenda, Indicacao.Dados.Configuracoes,
            new(Indicacao.Chamadas, Indicacao.Dados.Processos, Indicacao.Dados.Codecs, Indicacao.Dados.Fuso));
        AgendamentoDaSessao agenda = new(null!, Agenda, regras, null!, null!);
        MarcacaoDasEntrevistasDaAnalise servico = new(leitura, regras, new(Indicacao.Encaminhamentos), agenda);
        return servico.AgendarEsperaDaAnaliseAsync(Indicacao.ProcessoId, Pessoas[0].ChamadaId, Analise, Agora, CancellationToken.None);
    }

    private void AdicionarPessoa(int indice)
    {
        ConvocacaoView pessoa = Indicacao.QueEnviou("LB_PPI");
        Pessoas.Add(pessoa);
        Indicacao.Encaminhamentos.PrimeirosEnvios.Add(new(pessoa.Id, "HABILITACAO", Agora.AddMinutes(indice)));
    }
}
