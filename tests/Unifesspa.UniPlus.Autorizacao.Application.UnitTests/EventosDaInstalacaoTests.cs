namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Mappings;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;

using static Unifesspa.UniPlus.Autorizacao.Application.UnitTests.DoublesDaInstalacao;

public sealed class EventosDaInstalacaoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ObterAsync_InstalacaoAusente_NaoRetornaTrilha()
    {
        IInstalacaoRepository repositorio = Substitute.For<IInstalacaoRepository>();
        (await new EventosDaInstalacao(repositorio).ObterAsync(Guid.NewGuid(), CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task ObterAsync_InstalacaoConfirmada_RetornaEventosSemExcecaoDoTermo()
    {
        Instalacao instalacao = AguardandoCodigo(Agora);
        instalacao.Confirmar(Agora);
        TentativaDeInstalacao[] tentativas =
        [
            TentativaDeInstalacao.Registrar(instalacao.Id, Executor, ResultadoDaTentativaDeInstalacao.CodigoReenviado, Agora),
            TentativaDeInstalacao.Registrar(instalacao.Id, Executor, ResultadoDaTentativaDeInstalacao.CodigoErrado, Agora),
        ];
        IReadOnlyList<EventoDaTrilhaDto> trilha = await ObterAsync(instalacao, tentativas);
        trilha.Select(evento => evento.Tipo.Codigo).Should().Contain("INSTALACAO_CONFIRMADA");
        trilha.Select(evento => evento.Tipo.Codigo).Should().NotContain("INSTALACAO_SEM_ACEITE_DO_TERMO");
    }

    [Fact]
    public async Task ObterAsync_DocumentoRecusado_RetornaRecusa()
    {
        Instalacao instalacao = Iniciada(instante: Agora);
        instalacao.ConfirmarDocumento("etag");
        instalacao.RegistrarDocumentoRecusado(Agora);
        (await ObterAsync(instalacao, [])).Select(evento => evento.Tipo.Codigo).Should().Contain("DOCUMENTO_DE_DESIGNACAO_RECUSADO");
    }

    [Fact]
    public async Task ObterAsync_InstalacaoCancelada_RetornaCancelamento()
    {
        Instalacao instalacao = Iniciada(instante: Agora);
        instalacao.Cancelar(Agora);
        (await ObterAsync(instalacao, [])).Select(evento => evento.Tipo.Codigo).Should().Contain("INSTALACAO_CANCELADA");
    }

    [Fact]
    public async Task ObterAsync_InstalacaoExpirada_RetornaExpiracao()
    {
        Instalacao instalacao = AguardandoCodigo(Agora);
        instalacao.RegistrarTentativa(false, Agora + Instalacao.PrazoDoCodigo);
        (await ObterAsync(instalacao, [])).Select(evento => evento.Tipo.Codigo).Should().Contain("INSTALACAO_EXPIRADA");
    }

    private static async Task<IReadOnlyList<EventoDaTrilhaDto>> ObterAsync(Instalacao instalacao, TentativaDeInstalacao[] tentativas)
    {
        IInstalacaoRepository repositorio = Substitute.For<IInstalacaoRepository>();
        repositorio.ObterParaLeituraAsync(instalacao.Id, Arg.Any<CancellationToken>()).Returns(instalacao);
        repositorio.ListarTentativasAsync(instalacao.Id, Arg.Any<CancellationToken>()).Returns(tentativas);
        return (await new EventosDaInstalacao(repositorio).ObterAsync(instalacao.Id, CancellationToken.None))!;
    }
}
