namespace Unifesspa.UniPlus.Ingresso.Application.UnitTests;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

using static CenarioDaProposta;

/// <summary>As permissões que a publicação confere sob a trava, antes de ler qualquer dado da chamada.</summary>
public sealed class PublicacaoDaChamadaPermissaoTests
{
    private static readonly DomainError NaoEncontrado = new("Processo.NaoEncontrado", "Não encontrado.");

    // Na ordem em que são perguntadas.
    private static readonly PermissionRequirement[] DaPublicacao =
    [
        PermissaoIngresso.ChamadasPublicar.Requisito,
        PermissaoIngresso.ChamadasConsultar.Requisito,
        PermissaoDePublicarDocumentosDaFase.Requisito,
    ];

    private static readonly PermissaoIngresso[] DosDados =
    [
        PermissaoIngresso.ConvocacoesConsultar,
        PermissaoIngresso.DadosIdentificadoresConsultar,
        PermissaoIngresso.DadosSensiveisConsultar,
    ];

    private readonly CenarioDaProposta _cenario = new();
    private readonly IAcessoNaFaseDoProcesso _acessos = Substitute.For<IAcessoNaFaseDoProcesso>();
    private readonly IChamadaRepository _chamadas = Substitute.For<IChamadaRepository>();

    [Fact(DisplayName = "Sem permissão de publicar, a recusa é a de fase não encontrada e a de consultar nem é perguntada")]
    public async Task Publicar_SemPublicar_RecusaESeEncerra()
    {
        Responder(PermissaoIngresso.ChamadasPublicar, ResultadoDoAcesso.Negado, NaoEncontrado);

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync();

        resultado.Error.Should().Be(NaoEncontrado);
        await _acessos.DidNotReceive().ExigirAsync(
            PermissaoIngresso.ChamadasConsultar.Requisito, Processo, Fase, Arg.Any<CancellationToken>());
        NadaFoiLido();
    }

    [Fact(DisplayName = "Com publicar e sem consultar, a recusa diz qual permissão falta e nada é lido")]
    public async Task Publicar_SemConsultar_RecusaDizendoOQueFalta()
    {
        Responder(PermissaoIngresso.ChamadasPublicar, ResultadoDoAcesso.Permitido, null);
        Responder(PermissaoIngresso.ChamadasConsultar, ResultadoDoAcesso.Negado, NaoEncontrado);

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync();

        resultado.Error!.Code.Should().Be(ChamadaErrorCodes.SemPermissaoParaPublicar);
        resultado.Error.Message.Should().Contain("«Consultar chamadas»");
        NadaFoiLido();
    }

    [Fact(DisplayName = "Sem publicar os documentos da fase, a recusa diz qual permissão falta e nada é lido")]
    public async Task Publicar_SemPublicarDocumentosDaFase_RecusaDizendoOQueFalta()
    {
        PermitirTodas();
        Responder(PermissaoDePublicarDocumentosDaFase.Requisito, ResultadoDoAcesso.Negado, NaoEncontrado);

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync();

        resultado.Error!.Code.Should().Be(ChamadaErrorCodes.SemPermissaoParaPublicar);
        resultado.Error.Message.Should().Contain("«Publicar documentos da fase»");
        await _acessos.DidNotReceiveWithAnyArgs().ExigirSemEntregarDadoAsync(default!, default, default);
        NadaFoiLido();
    }

    [Theory(DisplayName = "Recusa que não é falta de permissão mantém a resposta própria")]
    [InlineData(ResultadoDoAcesso.IdentidadeIncompleta)]
    [InlineData(ResultadoDoAcesso.Impedido)]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente)]
    public async Task Publicar_OutraRecusaNaSegunda_MantemAResposta(ResultadoDoAcesso desfecho)
    {
        DomainError propria = new("Acesso.Proprio", "Recusa própria.");
        Responder(PermissaoIngresso.ChamadasPublicar, ResultadoDoAcesso.Permitido, null);
        Responder(PermissaoIngresso.ChamadasConsultar, desfecho, propria);

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync();

        resultado.Error.Should().Be(propria);
        NadaFoiLido();
    }

    [Theory(DisplayName = "Quem não pode ver os dados de quem convoca não publica, e a recusa diz qual permissão falta")]
    [InlineData(PermissaoIngresso.ConvocacoesConsultar, "«Consultar convocados»")]
    [InlineData(PermissaoIngresso.DadosIdentificadoresConsultar, "«Consultar nome e CPF mascarado dos convocados»")]
    [InlineData(PermissaoIngresso.DadosSensiveisConsultar, "«Consultar pedido do FADA dos convocados»")]
    public async Task Publicar_SemPoderVerOsDados_RecusaDizendoOQueFalta(PermissaoIngresso ausente, string nome)
    {
        PermitirTodas();
        ResponderSemEntregar(ausente, ResultadoDoAcesso.Negado, NaoEncontrado);

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync();

        resultado.Error!.Code.Should().Be(ChamadaErrorCodes.SemPermissaoParaPublicar);
        resultado.Error.Message.Should().Contain(nome);
        NadaFoiLido();
    }

    [Fact(DisplayName = "Das permissões de ver os dados, nenhuma é decidida pelo caminho que registra o acesso permitido")]
    public async Task Publicar_ComTodas_NaoRegistraAcessoADadoQueNaoEntrega()
    {
        PermitirTodas();

        await PublicarAsync();

        foreach (PermissaoIngresso permissao in DosDados)
        {
            await _acessos.DidNotReceive().ExigirAsync(permissao.Requisito, Processo, Fase, Arg.Any<CancellationToken>());
            await _acessos.Received(1).ExigirSemEntregarDadoAsync(
                permissao.Requisito, Processo, Fase, Arg.Any<CancellationToken>());
        }
    }

    [Fact(DisplayName = "O acesso é conferido depois da trava do processo")]
    public async Task Publicar_ComTodasAsPermissoes_ConfereDepoisDaTrava()
    {
        PermitirTodas();

        await PublicarAsync();

        Received.InOrder(() =>
        {
            _ = _cenario.Fases.TravarProcessoComExclusividadeAsync(Processo, Arg.Any<CancellationToken>());
            PerguntarPelaPublicacao();
            PerguntarPelosDados();
            _ = _cenario.Fases.LerAsync(Processo, Fase, Agora, Arg.Any<CancellationToken>());
        });
    }

    private void PerguntarPelaPublicacao()
    {
        foreach (PermissionRequirement permissao in DaPublicacao)
        {
            _ = _acessos.ExigirAsync(permissao, Processo, Fase, Arg.Any<CancellationToken>());
        }
    }

    private void PerguntarPelosDados()
    {
        foreach (PermissaoIngresso permissao in DosDados)
        {
            _ = _acessos.ExigirSemEntregarDadoAsync(permissao.Requisito, Processo, Fase, Arg.Any<CancellationToken>());
        }
    }

    private void Responder(PermissaoIngresso permissao, ResultadoDoAcesso desfecho, DomainError? recusa) =>
        Responder(permissao.Requisito, desfecho, recusa);

    private void Responder(PermissionRequirement permissao, ResultadoDoAcesso desfecho, DomainError? recusa) =>
        _acessos.ExigirAsync(permissao, Processo, Fase, Arg.Any<CancellationToken>())
            .Returns(new AcessoNaFase(desfecho, recusa));

    private void ResponderSemEntregar(PermissaoIngresso permissao, ResultadoDoAcesso desfecho, DomainError? recusa) =>
        _acessos.ExigirSemEntregarDadoAsync(permissao.Requisito, Processo, Fase, Arg.Any<CancellationToken>())
            .Returns(new AcessoNaFase(desfecho, recusa));

    private void PermitirTodas()
    {
        Responder(PermissaoIngresso.ChamadasPublicar, ResultadoDoAcesso.Permitido, null);
        Responder(PermissaoIngresso.ChamadasConsultar, ResultadoDoAcesso.Permitido, null);
        Responder(PermissaoDePublicarDocumentosDaFase.Requisito, ResultadoDoAcesso.Permitido, null);
        foreach (PermissaoIngresso permissao in DosDados)
        {
            ResponderSemEntregar(permissao, ResultadoDoAcesso.Permitido, null);
        }
    }

    private void NadaFoiLido()
    {
        _cenario.Fases.ReceivedCalls().Should().ContainSingle(
            chamada => chamada.GetMethodInfo().Name == nameof(IFaseNaVersaoVigente.TravarProcessoComExclusividadeAsync));
        _cenario.Classificacoes.ReceivedCalls().Should().BeEmpty();
        _chamadas.ReceivedCalls().Should().BeEmpty();
        _cenario.Atos.ReceivedCalls().Should().BeEmpty();
    }

    // Só o que se confere é o acesso: a publicação em si tem os seus testes.
    private async Task<Result<ChamadaPublicadaDto>> PublicarAsync()
    {
        _cenario.Fases.FormulariosSemPrazoDeEnvioAsync(default, default, default, default, default)
            .ReturnsForAnyArgs(Result<IReadOnlyList<FormularioSemPrazoDeEnvio>>.Success([]));
        _cenario.Fases.ClearReceivedCalls();
        PublicacaoDaChamada publicacao = new(
            _cenario.Fases, new MontagemDaProposta(_cenario.Fases, _cenario.Classificacoes), _chamadas,
            new ConvocacaoDaChamada(_cenario.Atos), Substitute.For<IUnitOfWork>(), Substitute.For<IAnalisesSemBancaDosConvocados>(),
            new FakeTimeProvider(Agora));

        return (await PublicarChamadaCommandHandler.Handle(
            new PublicarChamadaCommand(Processo, Fase, 1, Agora.AddDays(3), Agora.AddDays(8), null, Ato),
            _cenario.Fases, _acessos, publicacao, CancellationToken.None)).Resposta;
    }
}
