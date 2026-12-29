namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas.AgendaDasBancasNoBancoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.DisputaDeCadastrosDeTeste;

/// <summary>Quem registra a presença disputa a sessão com quem publica o resultado, com quem encerra a banca, com quem remarca a pessoa e com outra pessoa da banca.</summary>
public sealed class PresencaConcorrenteTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "Quem registra enquanto o resultado é publicado espera a publicação e é recusado por ela")]
    public async Task Registrar_DuranteAPublicacao_RecusaPeloResultado()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await ComAPresidenciaAsync();
        (Guid sessao, ParticipantePedido pessoa) = await SessaoIniciadaAsync(cenario);

        Result<SessaoDaBancaGravadaDto> registro = await DisputarAsync(fixture,
            transacao => PublicarAsync(transacao, cenario),
            transacao => PresenteAsync(transacao, cenario, sessao, pessoa));

        ConferirRecusas(registro, (null, AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado));
        (await RegistrosAsync(cenario, pessoa)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A publicação que começa durante o registro espera por ele, e o registro fica")]
    public async Task Publicar_DuranteORegistro_EsperaEOConserva()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await ComAPresidenciaAsync();
        (Guid sessao, ParticipantePedido pessoa) = await SessaoIniciadaAsync(cenario);

        await DisputarAsync(fixture,
            async transacao => (await PresenteAsync(transacao, cenario, sessao, pessoa)).IsSuccess.Should().BeTrue(),
            async transacao =>
            {
                await PublicarAsync(transacao, cenario);
                return true;
            });

        (await RegistrosAsync(cenario, pessoa)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Quem remarca a pessoa enquanto a falta é registrada espera e é recusado")]
    public async Task Remarcar_DuranteORegistroDaFalta_Recusa()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await ComAPresidenciaAsync();
        await using MotivosDaFaltaDeTeste motivos = new(cenario.Designacoes, cenario.Vinculos);
        Guid motivo = await motivos.IncluirAsync();
        (Guid sessao, ParticipantePedido pessoa) = await SessaoIniciadaAsync(cenario, terminada: true);

        Result<SessaoDaBancaGravadaDto> remarcacao = await DisputarAsync(fixture,
            async transacao => (await new ComandosDaAgendaNaTransacao(transacao, cenario)
                .RegistrarPresencasAsync(sessao, 1, null, new PresencaInformada(pessoa.ParticipacaoAnteriorId, "FALTA", motivo))).IsSuccess.Should().BeTrue(),
            transacao => new ComandosDaAgendaNaTransacao(transacao, cenario).AgendarAsync(Presencial, pessoa));

        ConferirRecusas(remarcacao, ("participantes[0].participacaoAnteriorId", SessaoDaBancaErrorCodes.RemarcacaoImpedida));
        (await cenario.ParticipacoesAsync(pessoa)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Quem registra a presença enquanto a pessoa é remarcada espera e é recusado pela versão da sessão")]
    public async Task Registrar_DuranteARemarcacao_RecusaPelaVersao()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await ComAPresidenciaAsync();
        (Guid sessao, ParticipantePedido pessoa) = await SessaoIniciadaAsync(cenario, terminada: true);

        Result<SessaoDaBancaGravadaDto> registro = await DisputarAsync(fixture,
            async transacao => (await new ComandosDaAgendaNaTransacao(transacao, cenario).AgendarAsync(Presencial, pessoa)).IsSuccess.Should().BeTrue(),
            transacao => PresenteAsync(transacao, cenario, sessao, pessoa));

        ConferirRecusas(registro, (null, SessaoDaBancaErrorCodes.PrecondicaoFalhou));
        (await RegistrosAsync(cenario, pessoa)).Should().BeEmpty();
    }

    [Fact]
    public async Task Registrar_AMesmaPessoaAoMesmoTempo_SoOPrimeiroVale()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await ComAPresidenciaAsync();
        (Guid sessao, ParticipantePedido pessoa) = await SessaoIniciadaAsync(cenario);

        Result<SessaoDaBancaGravadaDto> segundo = await DisputarAsync(fixture,
            async transacao => (await PresenteAsync(transacao, cenario, sessao, pessoa)).IsSuccess.Should().BeTrue(),
            transacao => PresenteAsync(transacao, cenario, sessao, pessoa));

        ConferirRecusas(segundo, (null, SessaoDaBancaErrorCodes.PrecondicaoFalhou));
        (await RegistrosAsync(cenario, pessoa)).Should().ContainSingle();
        IReadOnlyList<PresencaDaParticipacao> lidas = await ComandosDaAgendaNaTransacao.Repositorio(cenario.Contexto)
            .ListarPresencasAsync(sessao, [pessoa.ParticipacaoAnteriorId!.Value], CancellationToken.None);
        lidas.Should().ContainSingle().Which.Vigente!.Situacao.Should().Be(SituacaoDaPresenca.Presente);
    }

    [Fact(DisplayName = "A designação revogada enquanto o registro espera recusa sem gravar nada")]
    public async Task Registrar_DesignacaoRevogadaDuranteAEspera_Recusa()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        DesignacaoNaBanca designacao = await cenario.Designacoes.DesignarAsync(
            cenario.Vinculos, ComandosDaAgendaNaTransacao.Autora, FuncaoNaBanca.Presidencia);
        (Guid sessao, ParticipantePedido pessoa) = await SessaoIniciadaAsync(cenario);

        Result<SessaoDaBancaGravadaDto> registro = await DisputarAsync(fixture,
            async transacao => (await ApoioDoBloqueioDaBanca.RevogarAsync(transacao, cenario.Designacoes, cenario.Vinculos, designacao.Id, TimeProvider.System))
                .IsSuccess.Should().BeTrue(),
            transacao => PresenteAsync(transacao, cenario, sessao, pessoa));

        ConferirRecusas(registro, (null, AtoDaBancaErrorCodes.DesignacaoMudou));
        (await RegistrosAsync(cenario, pessoa)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem registra enquanto a banca é encerrada espera o encerramento e é recusado por ele")]
    public async Task Registrar_DuranteOEncerramento_RecusaPelaBancaEncerrada()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await ComAPresidenciaAsync();
        (Guid sessao, ParticipantePedido pessoa) = await SessaoIniciadaAsync(cenario);

        Result<SessaoDaBancaGravadaDto> registro = await DisputarAsync(fixture,
            transacao => EncerrarAsync(transacao, cenario),
            transacao => PresenteAsync(transacao, cenario, sessao, pessoa));

        ConferirRecusas(registro, (null, CadastroDaBancaErrorCodes.BancaEncerrada));
        (await RegistrosAsync(cenario, pessoa)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O encerramento que começa durante o registro espera por ele, e o registro fica")]
    public async Task Encerrar_DuranteORegistro_EsperaEOConserva()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await ComAPresidenciaAsync();
        (Guid sessao, ParticipantePedido pessoa) = await SessaoIniciadaAsync(cenario);

        await DisputarAsync(fixture,
            async transacao => (await PresenteAsync(transacao, cenario, sessao, pessoa)).IsSuccess.Should().BeTrue(),
            async transacao =>
            {
                await EncerrarAsync(transacao, cenario);
                return true;
            });

        (await RegistrosAsync(cenario, pessoa)).Should().ContainSingle();
    }

    private async Task<AgendaDasBancasNoBancoDeTeste> ComAPresidenciaAsync()
    {
        AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        await cenario.Designacoes.DesignarAsync(cenario.Vinculos, ComandosDaAgendaNaTransacao.Autora, FuncaoNaBanca.Presidencia);
        return cenario;
    }

    private static async Task<(Guid Sessao, ParticipantePedido Pessoa)> SessaoIniciadaAsync(AgendaDasBancasNoBancoDeTeste cenario, bool terminada = false)
    {
        (Guid sessao, ParticipantePedido[] pessoas) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());
        await ComecarAsync(cenario.Contexto, sessao, terminada);
        return (sessao, pessoas[0]);
    }

    private static Task<Result<SessaoDaBancaGravadaDto>> PresenteAsync(
        TransacaoQueRetemBloqueios transacao, AgendaDasBancasNoBancoDeTeste cenario, Guid sessao, ParticipantePedido pessoa) =>
        new ComandosDaAgendaNaTransacao(transacao, cenario)
            .RegistrarPresencasAsync(sessao, 1, null, new PresencaInformada(pessoa.ParticipacaoAnteriorId, "PRESENTE", null));

    // Quem publica bloqueia o processo para escrita antes de gravar o ato.
    private static async Task PublicarAsync(TransacaoQueRetemBloqueios transacao, AgendaDasBancasNoBancoDeTeste cenario)
    {
        await ProcessoSeletivoRepositoryDeTeste.Criar(transacao.Contexto).TravarAsync(cenario.Banca.ProcessoSeletivoId);
        await DisputaPelaRotaDeTeste.IncluirResultadoSemChamadaAsync(transacao.Contexto, cenario.Banca.ProcessoSeletivoId);
    }

    // O bloqueio é o do encerramento pela unidade. A situação é gravada direto, porque há pessoa sem resultado e a unidade não encerraria.
    private static async Task EncerrarAsync(TransacaoQueRetemBloqueios transacao, AgendaDasBancasNoBancoDeTeste cenario)
    {
        Guid bancaId = cenario.Vinculos.BancaId;
        await ApoioDoBloqueioDaBanca.Repositorio(transacao, ApoioDoBloqueioDaBanca.EsperaMaxima)
            .TravarParaEncaminharAsync(cenario.Banca.ProcessoSeletivoId, [bancaId], CancellationToken.None);
        CadastroDaBanca cadastro = CadastroDaBanca.AbrirParaDeclarada(
            await transacao.Contexto.Set<IdentidadeDaBanca>().SingleAsync(banca => banca.Id == bancaId));
        cadastro.Encerrar(ComandosDaAgendaNaTransacao.Autora, DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        transacao.Contexto.Add(cadastro);
        await transacao.Contexto.SaveChangesAsync();
    }

    private static async Task<IReadOnlyList<PresencaNaSessao>> RegistrosAsync(AgendaDasBancasNoBancoDeTeste cenario, ParticipantePedido pessoa) =>
        await cenario.Contexto.PresencasNaSessao.AsNoTracking()
            .Where(registro => registro.ParticipacaoId == pessoa.ParticipacaoAnteriorId).ToListAsync();

    private static void ConferirRecusas(Result<SessaoDaBancaGravadaDto> resultado, params (string? Campo, string Codigo)[] recusas) =>
        resultado.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(recusas);
}
