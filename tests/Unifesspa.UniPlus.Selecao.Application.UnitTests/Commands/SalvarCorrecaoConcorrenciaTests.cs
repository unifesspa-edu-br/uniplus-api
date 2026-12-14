namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static SalvarDeTeste;

public sealed class SalvarCorrecaoConcorrenciaTests
{
    [Fact]
    public async Task Handle_PrecondicaoObsoleta_RecusaAntesDaDisputa()
    {
        Cenario cenario = CriarCenario(rascunho: true);
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, "\"obsoleta\"");
        resultado.Error!.Code.Should().Be(InscricaoErrorCodes.PrecondicaoFalhou);
        TextoSemTermosTecnicosDeTeste.Conferir(resultado.Error.Message, "Recarregue a inscrição para ver a versão atual e refaça a alteração.");
        await cenario.Inscricoes.DidNotReceiveWithAnyArgs().TentarAvancarRevisaoAsync(default, default, default, default);
        await cenario.Correcoes.DidNotReceiveWithAnyArgs().GravarAsync(default!, default);
    }

    [Fact]
    public async Task Handle_TitularDivergente_NaoLeCorrecoes()
    {
        Cenario cenario = CriarCenario();
        Result<InscricaoDto> resultado = await Handle(
            new SalvarInscricaoCommand(ProcessoId, new InscricaoRequest(null, null, null, null), PrecondicaoIfMatch.DeTags([cenario.Inscricao.ETag])),
            Rascunho(cenario.Consultas, cenario.Processos, cenario.Codecs, DivulgacaoDeTeste.Relogio, cenario.Correcoes),
            cenario.Inscricoes, cenario.UnidadeDeTrabalho, UsuarioComCpf(PersonasDeTeste.KevinCarvalho, "outra-conta"), correcoes: cenario.Correcoes);
        resultado.Error!.Code.Should().Be(InscricaoErrorCodes.DonoDivergente);
        await cenario.Correcoes.DidNotReceiveWithAnyArgs().ObterDaInscricaoAsync(default, default);
    }

    [Fact]
    public async Task Handle_Cancelada_NaoLeCorrecoes()
    {
        Cenario cenario = CriarCenario();
        cenario.Inscricao.Cancelar(null, "titular", DateTimeOffset.UnixEpoch, PrecondicaoIfMatch.DeTags([cenario.Inscricao.ETag])).IsSuccess.Should().BeTrue();
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, cenario.Inscricao.ETag);
        resultado.Error!.Code.Should().Be(InscricaoErrorCodes.InscricaoCancelada);
        await cenario.Correcoes.DidNotReceiveWithAnyArgs().ObterDaInscricaoAsync(default, default);
    }

    [Fact]
    public async Task Handle_CanceladaForaDoPeriodo_RecusaCancelamento()
    {
        Cenario cenario = CriarCenario();
        cenario.Inscricao.Cancelar(null, "titular", DateTimeOffset.UnixEpoch, PrecondicaoIfMatch.DeTags([cenario.Inscricao.ETag])).IsSuccess.Should().BeTrue();
        cenario.Consultas.ConfigurarLeituraDoDono(cenario.Inscricao);
        Result<InscricaoDto> resultado = await Handle(new SalvarInscricaoCommand(ProcessoId, new InscricaoRequest(null, null, null, null), PrecondicaoIfMatch.DeTags([cenario.Inscricao.ETag])),
            Rascunho(cenario.Consultas, cenario.Processos, cenario.Codecs, new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo.AddMonths(1)), cenario.Correcoes),
            cenario.Inscricoes, cenario.UnidadeDeTrabalho, UsuarioComCpf(PersonasDeTeste.KevinCarvalho), correcoes: cenario.Correcoes);
        resultado.Error!.Code.Should().Be(InscricaoErrorCodes.InscricaoCancelada);
        await cenario.Correcoes.DidNotReceiveWithAnyArgs().ObterDaInscricaoAsync(default, default);
    }

    private static Task<Result<InscricaoDto>> SalvarAsync(Cenario cenario, string etag, InscricaoRequest? request = null) =>
        HandleComPrazo(new SalvarInscricaoCommand(ProcessoId, request ?? new InscricaoRequest(null, null, null, null), PrecondicaoIfMatch.DeTags([etag])),
            Rascunho(cenario.Consultas, cenario.Processos, cenario.Codecs, DivulgacaoDeTeste.Relogio, cenario.Correcoes),
            cenario.Inscricoes, cenario.UnidadeDeTrabalho, UsuarioComCpf(PersonasDeTeste.KevinCarvalho), null,
            (cenario.Correcoes, new PrazoDoFormularioResolver(cenario.Processos, cenario.Codecs)));

    private static Cenario CriarCenario(bool rascunho = false)
    {
        (VersaoConfiguracao versao, ConfiguracaoPublicada configuracao) = MontarVersaoComItem(
            DadoColetadoDeTeste.Coletando("APELIDO", 0).ComRotulo("Apelido").DeTexto("LIVRE").Construir());
        Inscricao inscricao = InscricaoEnviada(versao, configuracao, rascunho);
        IInscricaoRepository inscricoes = Substitute.For<IInscricaoRepository>();
        IConsultasDaInscricaoDoDono consultas = Substitute.For<IConsultasDaInscricaoDoDono>();
        consultas.ConfigurarLeituraDoDono(inscricao);
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        DivulgacaoDeTeste.ConfigurarVersao(processos, codecs, versao, configuracao);
        ICorrecaoPendenteRepository correcoes = Substitute.For<ICorrecaoPendenteRepository>();
        correcoes.ObterDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>())
            .Returns(new CorrecoesDaInscricao(inscricao.Id, new Dictionary<string, Guid>(StringComparer.Ordinal)
            { [ContextoDaVersaoFixadaResolver.Admitidas(configuracao).Formularios.FormularioDoDado("APELIDO")!] = Guid.CreateVersion7() }, []));
        return new Cenario(inscricao, inscricoes, processos, codecs, correcoes, Substitute.For<IUnitOfWork>(), (versao, configuracao)) { Consultas = consultas };
    }

    private static Inscricao InscricaoEnviada(VersaoConfiguracao versao, ConfiguracaoPublicada configuracao, bool rascunho)
    {
        Inscricao inscricao = Inscricao.Iniciar(ProcessoId, PersonasDeTeste.KevinCarvalho, "conta-1", "https://issuer", versao.Id, ContextoDaVersaoFixadaResolver.Admitidas(configuracao)).Value!;
        if (!rascunho) inscricao = InscricaoEnviadaDeTeste.Enviar(inscricao);
        RespostasAdmitidas admitidas = ContextoDaVersaoFixadaResolver.Admitidas(configuracao);
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(versao.Id, inscricao.Formulario.Preenchimento,
            inscricao.Formulario.Derivados, admitidas.Definicoes, admitidas.Formularios);
        inscricao = Inscricao.Reidratar(inscricao.Id, inscricao.ProcessoSeletivoId, inscricao.Titular, inscricao.Estado,
            formulario, inscricao.Revisao, new DatasDeGravacaoDaInscricao(inscricao.CreatedAt, inscricao.UpdatedAt));
        return inscricao;
    }

    private sealed record Cenario(Inscricao Inscricao, IInscricaoRepository Inscricoes, IProcessoSeletivoRepository Processos,
        IRegistroCodecsEnvelope Codecs, ICorrecaoPendenteRepository Correcoes, IUnitOfWork UnidadeDeTrabalho,
        (VersaoConfiguracao Versao, ConfiguracaoPublicada Configuracao) Publicacao)
    {
        public required IConsultasDaInscricaoDoDono Consultas { get; init; }
    }
}
