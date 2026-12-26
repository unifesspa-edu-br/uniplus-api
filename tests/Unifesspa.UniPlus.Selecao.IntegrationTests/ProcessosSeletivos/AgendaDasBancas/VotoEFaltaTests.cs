namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas.AgendaDasBancasNoBancoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.DisputaDeCadastrosDeTeste;

/// <summary>O voto e a falta não convivem, e quem grava um espera o outro pelo bloqueio da avaliação.</summary>
public sealed class VotoEFaltaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>, IDisposable
{
    private readonly ServiceProvider _servicos = new ServiceCollection().AddLogging()
        .AddUniPlusEncryption(configure: static opcoes =>
        {
            opcoes.Provider = "local";
            opcoes.LocalKey = Convert.ToBase64String(new byte[32]);
        })
        .BuildServiceProvider();

    private CifradorDoParecer Cifrador => new(
        _servicos.GetRequiredService<IUniPlusEncryptionService>(), _servicos.GetRequiredService<IUniPlusBlindIndexService>());

    public void Dispose() => _servicos.Dispose();

    [Fact(DisplayName = "O voto vale com a votação aberta e continua valendo depois do empate")]
    public async Task Listar_VotoAbertoEEmpatado_DizQueOVotoVale()
    {
        await using CenarioDoVoto cenario = await CriarCenarioAsync();
        (await cenario.HaVotoAsync()).Should().BeFalse();
        await cenario.VotarAsync(cenario.Agenda.Contexto, votacao: 1);
        (await cenario.HaVotoAsync()).Should().BeTrue();

        await cenario.EncerrarAsync(numero: 1, empatada: true);

        (await cenario.HaVotoAsync()).Should().BeTrue();
    }

    [Fact(DisplayName = "A votação devolvida sem parecer deixa de valer, e o voto da seguinte volta a valer")]
    public async Task Listar_VotacaoDevolvidaSemParecer_SoOVotoNovoVale()
    {
        await using CenarioDoVoto cenario = await CriarCenarioAsync();
        await cenario.VotarAsync(cenario.Agenda.Contexto, votacao: 1);
        await cenario.DevolverAsync(await cenario.EncerrarAsync(numero: 1, empatada: false));
        (await cenario.HaVotoAsync()).Should().BeFalse();

        await cenario.VotarAsync(cenario.Agenda.Contexto, votacao: 2);

        (await cenario.HaVotoAsync()).Should().BeTrue();
    }

    [Fact]
    public async Task Registrar_PessoaComVoto_RecusaAFaltaEAceitaAPresenca()
    {
        await using CenarioDoVoto cenario = await CriarCenarioAsync();
        await cenario.ComecarASessaoAsync();
        await cenario.VotarAsync(cenario.Agenda.Contexto, votacao: 1);

        await using TransacaoQueRetemBloqueios transacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        ConferirRecusas(await cenario.FaltaAsync(transacao), ("registros[0].situacao", AvaliacaoDaConvocacaoErrorCodes.JaTemVoto));
        (await cenario.PresencaAsync(transacao)).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "A falta pedida durante o voto espera por ele e é recusada")]
    public async Task Registrar_DuranteOVoto_EsperaERecusaAFalta()
    {
        await using CenarioDoVoto cenario = await CriarCenarioAsync();
        await cenario.ComecarASessaoAsync();

        Result<SessaoDaBancaGravadaDto> falta = await DisputarAsync(fixture,
            async transacao =>
            {
                await cenario.TravarAAvaliacaoAsync(transacao);
                await cenario.VotarAsync(transacao.Contexto, votacao: 1);
            },
            cenario.FaltaAsync);

        ConferirRecusas(falta, ("registros[0].situacao", AvaliacaoDaConvocacaoErrorCodes.JaTemVoto));
    }

    [Fact(DisplayName = "O voto pedido durante o registro da falta espera por ele e encontra a falta")]
    public async Task Votar_DuranteORegistroDaFalta_EsperaEVeAFalta()
    {
        await using CenarioDoVoto cenario = await CriarCenarioAsync();
        await cenario.ComecarASessaoAsync();

        bool temFalta = await DisputarAsync(fixture,
            async transacao => (await cenario.FaltaAsync(transacao)).IsSuccess.Should().BeTrue(),
            async transacao =>
            {
                await cenario.TravarAAvaliacaoAsync(transacao);
                return await ComandosDaAgendaNaTransacao.Repositorio(transacao.Contexto)
                    .TemFaltaVigenteAsync(cenario.AvaliacaoId, CancellationToken.None);
            });

        temFalta.Should().BeTrue();
    }

    [Fact(DisplayName = "A alteração da sessão pedida durante o voto espera por ele e grava, sem impasse")]
    public async Task Alterar_DuranteOVoto_EsperaEGrava()
    {
        await using CenarioDoVoto cenario = await CriarCenarioAsync();

        Result<SessaoDaBancaGravadaDto> alteracao = await DisputarAsync(fixture,
            async transacao =>
            {
                await cenario.TravarAAvaliacaoAsync(transacao);
                await cenario.VotarAsync(transacao.Contexto, votacao: 1);
            },
            cenario.AlterarOLocalAsync);

        alteracao.IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O voto pedido durante a alteração da sessão espera por ela, sem impasse")]
    public async Task Votar_DuranteAAlteracao_Espera()
    {
        await using CenarioDoVoto cenario = await CriarCenarioAsync();

        bool votou = await DisputarAsync(fixture,
            async transacao => (await cenario.AlterarOLocalAsync(transacao)).IsSuccess.Should().BeTrue(),
            async transacao =>
            {
                await cenario.TravarAAvaliacaoAsync(transacao);
                await cenario.VotarAsync(transacao.Contexto, votacao: 1);
                return true;
            });

        votou.Should().BeTrue();
    }

    [Fact(DisplayName = "A recusa de alterar é a mesma para a falta e para a presença de quem já tem voto, mesmo com o motivo")]
    public async Task Alterar_FaltaOuPresencaComVoto_MesmaRecusa()
    {
        await using CenarioDoVoto comFalta = await CriarCenarioAsync();
        await RegistrarNaSessaoTerminadaAsync(comFalta, comFalta.FaltaAsync);
        await using CenarioDoVoto comVoto = await CriarCenarioAsync();
        await RegistrarNaSessaoTerminadaAsync(comVoto, comVoto.PresencaAsync);
        await comVoto.VotarAsync(comVoto.Agenda.Contexto, votacao: 1);

        (await AlterarComMotivoAsync(comFalta)).Should().Be(SessaoDaBancaErrors.RemarcacaoDaSessaoImpedida().Message);
        (await AlterarComMotivoAsync(comVoto)).Should().Be(SessaoDaBancaErrors.RemarcacaoDaSessaoImpedida().Message);
    }

    private async Task RegistrarNaSessaoTerminadaAsync(
        CenarioDoVoto cenario, Func<TransacaoQueRetemBloqueios, Task<Result<SessaoDaBancaGravadaDto>>> registrar)
    {
        await ComecarAsync(cenario.Agenda.Contexto, cenario.SessaoId, terminada: true);
        await using TransacaoQueRetemBloqueios transacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await registrar(transacao)).IsSuccess.Should().BeTrue();
        await transacao.ConfirmarAsync();
    }

    private async Task<string> AlterarComMotivoAsync(CenarioDoVoto cenario)
    {
        await using TransacaoQueRetemBloqueios transacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Result<SessaoDaBancaGravadaDto> alteracao = await new ComandosDaAgendaNaTransacao(transacao, cenario.Agenda)
        {
            MotivoDaRemarcacao = "Motivo fictício.",
        }.AlterarAsync(cenario.SessaoId, 2, Presencial with { Local = "Sala 4 do prédio de teste" });
        return alteracao.Errors.Should().ContainSingle().Which.Error.Message;
    }

    private async Task<CenarioDoVoto> CriarCenarioAsync()
    {
        AgendaDasBancasNoBancoDeTeste agenda = await CriarAsync(fixture);
        DesignacaoNaBanca presidencia = await agenda.Designacoes.DesignarAsync(
            agenda.Vinculos, ComandosDaAgendaNaTransacao.Autora, FuncaoNaBanca.Presidencia);
        MotivosDaFaltaDeTeste motivos = new(agenda.Designacoes, agenda.Vinculos);
        Guid motivo = await motivos.IncluirAsync();
        (Guid sessao, ParticipantePedido[] pessoas) = await agenda.AgendarAsync(Presencial, await agenda.NovaPessoaAsync());
        Guid avaliacaoId = (await agenda.LerAsync(pessoas[0])).Single().AvaliacaoId;
        return new(agenda, motivos, new(sessao, pessoas[0].ParticipacaoAnteriorId!.Value, avaliacaoId, presidencia.Id, motivo), Cifrador);
    }

    private static void ConferirRecusas(Result<SessaoDaBancaGravadaDto> resultado, params (string? Campo, string Codigo)[] recusas) =>
        resultado.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(recusas);
}
