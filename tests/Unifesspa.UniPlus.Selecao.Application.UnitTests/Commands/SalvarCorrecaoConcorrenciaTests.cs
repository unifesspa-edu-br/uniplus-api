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
    public async Task Handle_DisputaPerdida_RecusaPrecondicaoSemGravarCorrecao()
    {
        Cenario cenario = CriarCenario();
        int revisao = cenario.Inscricao.Revisao;
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, cenario.Inscricao.ETag);
        resultado.Error!.Code.Should().Be(InscricaoErrorCodes.PrecondicaoFalhou);
        TextoSemTermosTecnicosDeTeste.Conferir(resultado.Error.Message, "Recarregue a inscrição para ver a versão atual e refaça a alteração.");
        await cenario.Inscricoes.Received(1).TentarAvancarRevisaoAsync(cenario.Inscricao.Id, revisao, false, Arg.Any<CancellationToken>());
        await cenario.Correcoes.DidNotReceiveWithAnyArgs().GravarAsync(default!, default);
        await cenario.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        cenario.UnidadeDeTrabalho.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Handle_PrecondicaoObsoleta_RecusaAntesDaDisputa()
    {
        Cenario cenario = CriarCenario();
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, "\"obsoleta\"");
        resultado.Error!.Code.Should().Be(InscricaoErrorCodes.PrecondicaoFalhou);
        TextoSemTermosTecnicosDeTeste.Conferir(resultado.Error.Message, "Recarregue a inscrição para ver a versão atual e refaça a alteração.");
        await cenario.Inscricoes.DidNotReceiveWithAnyArgs().TentarAvancarRevisaoAsync(default, default, default, default);
        await cenario.Correcoes.DidNotReceiveWithAnyArgs().GravarAsync(default!, default);
    }

    [Fact]
    public async Task Handle_EnviadaComRespostaValida_GravaCorrecaoEDevolveVisao()
    {
        Cenario cenario = CriarCenario();
        cenario.Inscricoes.TentarAvancarRevisaoAsync(cenario.Inscricao.Id, cenario.Inscricao.Revisao, false, Arg.Any<CancellationToken>()).Returns(true);
        string etagAnterior = cenario.Inscricao.ETag;
        InscricaoRequest request = new(null, new Dictionary<string, JsonElement> { ["APELIDO"] = JsonSerializer.SerializeToElement("Teste") }, null, null);
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, etagAnterior, request);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Formulario.Respostas["APELIDO"].GetString().Should().Be("Teste");
        resultado.Value.ETag.Should().NotBe(etagAnterior);
        cenario.Inscricao.Formulario.Preenchimento.Respostas.Should().NotContainKey("APELIDO");
        await cenario.Correcoes.Received(1).GravarAsync(Arg.Any<CorrecoesDaInscricao>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_EnviadaComNovaVersaoDivulgada_PreservaVersaoFixada()
    {
        Cenario cenario = CriarCenario();
        VersaoConfiguracao divulgada = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(ProcessoId);
        DivulgacaoDeTeste.ConfigurarFixadaEDivulgada(cenario.Processos, cenario.Codecs, cenario.Publicacao.Configuracao,
            (cenario.Publicacao.Versao, DivulgacaoDeTeste.FimDoPeriodo), (divulgada, DivulgacaoDeTeste.FimDoPeriodo));
        cenario.Inscricoes.TentarAvancarRevisaoAsync(cenario.Inscricao.Id, cenario.Inscricao.Revisao, false, Arg.Any<CancellationToken>()).Returns(true);
        Result<InscricaoDto> resultado = await SalvarAsync(cenario, cenario.Inscricao.ETag);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Formulario.VersaoFormularioId.Should().Be(cenario.Publicacao.Versao.Id);
        cenario.Inscricao.Formulario.VersaoFormularioId.Should().NotBe(divulgada.Id);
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
            (cenario.Correcoes, new PrazoDoFormularioResolver(cenario.Processos, cenario.Codecs, DivulgacaoDeTeste.Fuso())));

    private static Cenario CriarCenario()
    {
        (VersaoConfiguracao versao, ConfiguracaoPublicada configuracao) = MontarVersaoComItem(
            DadoColetadoDeTeste.Coletando("APELIDO", 0).ComRotulo("Apelido").DeTexto("LIVRE").Construir());
        Inscricao inscricao = InscricaoEnviada(versao, configuracao);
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

    private static Inscricao InscricaoEnviada(VersaoConfiguracao versao, ConfiguracaoPublicada configuracao)
    {
        Inscricao inscricao = InscricaoEnviadaDeTeste.Enviar(Inscricao.Iniciar(ProcessoId, PersonasDeTeste.KevinCarvalho, "conta-1", "https://issuer", versao.Id, ContextoDaVersaoFixadaResolver.Admitidas(configuracao)).Value!);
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
