namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// O registro de quem abre o documento de ato enviado para publicação, pelas duas rotas. A persona do cenário só tem as
/// permissões de publicar, sem nenhuma permissão sobre dados.
/// </summary>
public sealed class RegistroDaLeituraDoDocumentoDeAtoTests
{
    private const string Endereco = "https://armazenamento.teste/leitura";

    private readonly CenarioDoDocumentoAPublicar _cenario = new CenarioDoDocumentoAPublicar().ComProcessoPublicadoComoDono();
    private readonly Guid _faseId = Guid.CreateVersion7();

    public RegistroDaLeituraDoDocumentoDeAtoTests()
    {
        _cenario.ComFaseDaRota(_faseId);
        _cenario.Verificados.GerarUrlDeLeituraAsync(default!, default!, default, default).ReturnsForAnyArgs(Endereco);
    }

    [Fact(DisplayName = "Pela rota da fase, a leitura é registrada uma vez, com o documento, como dado pessoal e sem inscrição")]
    public async Task RotaDaFase_RegistraODocumentoDeAto()
    {
        DocumentoAPublicar documento = DocumentoDaFase(_faseId);

        (await _cenario.AbrirAsync(documento.Id, _faseId)).Value!.Url.Should().Be(new Uri(Endereco));

        ExigirRegistro(documento, PermissaoSelecao.DocumentosDaFasePublicar, ClassificacaoDeProtecao.Pessoal);
    }

    [Fact(DisplayName = "O endereço só é emitido depois que a gravação do registro termina")]
    public async Task GravacaoEmAndamento_EsperaParaEmitirOEndereco()
    {
        DocumentoAPublicar documento = DocumentoDaFase(_faseId);
        TaskCompletionSource gravacao = new();
        _cenario.Decisoes.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(gravacao.Task);

        Task<Result<AcessoDocumentoAPublicarDto>> abertura = _cenario.AbrirAsync(documento.Id, _faseId);

        ExigirRegistro(documento, PermissaoSelecao.DocumentosDaFasePublicar, ClassificacaoDeProtecao.Pessoal);
        await ExigirSemEnderecoAsync();
        gravacao.SetResult();
        (await abertura).Value!.Url.Should().Be(new Uri(Endereco));
    }

    [Theory(DisplayName = "Pela rota do processo, é registrada a leitura do documento de ato sem fase e a do de uma fase que a unidade dona conduz")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RotaDoProcesso_RegistraODocumentoDeAto(bool enviadoParaAFase)
    {
        _cenario.ComFasesPublicadas(CenarioDoDocumentoAPublicar.Fase(_faseId, _cenario.UnidadeDona));
        DocumentoAPublicar documento = enviadoParaAFase ? DocumentoDaFase(_faseId) : DocumentoSemFase(FinalidadeDoDocumento.DocumentoDeAto);

        (await _cenario.AbrirAsync(documento.Id, faseDaRota: null)).IsSuccess.Should().BeTrue();

        ExigirRegistro(documento, PermissaoSelecao.ProcessosPublicar, ClassificacaoDeProtecao.Interno);
    }

    [Theory(DisplayName = "O PDF do edital e o anexo do edital abrem sem registro de leitura")]
    [InlineData(FinalidadeDoDocumento.DocumentoDoEdital)]
    [InlineData(FinalidadeDoDocumento.AnexoDoEdital)]
    public async Task DocumentosDoEdital_AbremSemRegistro(FinalidadeDoDocumento finalidade)
    {
        DocumentoAPublicar documento = DocumentoSemFase(finalidade);

        (await _cenario.AbrirAsync(documento.Id, faseDaRota: null)).IsSuccess.Should().BeTrue();

        await ExigirNadaRegistradoAsync();
    }

    [Theory(DisplayName = "Se o registro falha, a falha segue e o endereço não é emitido")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RegistroFalha_NaoEmiteOEndereco(bool pelaRotaDaFase)
    {
        DocumentoAPublicar documento = pelaRotaDaFase ? DocumentoDaFase(_faseId) : DocumentoSemFase(FinalidadeDoDocumento.DocumentoDeAto);
        _cenario.Decisoes.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(
            Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("registro fora do ar"))));

        Func<Task> abrir = () => _cenario.AbrirAsync(documento.Id, pelaRotaDaFase ? _faseId : null);

        await abrir.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        await ExigirSemEnderecoAsync();
    }

    [Theory(DisplayName = "Quem perde a permissão depois de passar pela rota não recebe o endereço, e a recusa fica registrada")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PermissaoPerdida_RecusaERegistraANegativa(bool pelaRotaDaFase)
    {
        DocumentoAPublicar documento = pelaRotaDaFase ? DocumentoDaFase(_faseId) : DocumentoSemFase(FinalidadeDoDocumento.DocumentoDeAto);
        _cenario.Decisoes.Retirar(pelaRotaDaFase ? PermissaoSelecao.DocumentosDaFasePublicar : PermissaoSelecao.ProcessosPublicar);

        (await _cenario.AbrirAsync(documento.Id, pelaRotaDaFase ? _faseId : null)).Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);

        await _cenario.Decisoes.Verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(d => d.Single() is DecisaoNegada), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
        await ExigirSemEnderecoAsync();
    }

    [Fact(DisplayName = "Sem unidade da fase em que decidir, recusa sem registrar e sem emitir o endereço")]
    public async Task FaseSemUnidade_RecusaSemRegistrar()
    {
        DocumentoAPublicar documento = DocumentoDaFase(Guid.CreateVersion7());

        (await _cenario.AbrirAsync(documento.Id, documento.FaseId)).Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);

        await ExigirNadaRegistradoAsync();
        await ExigirSemEnderecoAsync();
    }

    [Fact(DisplayName = "O documento pendente, o inexistente e o de outra fase são recusados sem registro de leitura")]
    public async Task DocumentoQueNaoAbre_NaoRegistra()
    {
        DocumentoAPublicar pendente = CenarioDoDocumentoAPublicar.PendenteDaFase(_cenario.ProcessoId, _faseId);
        _cenario.Documentos.ObterPorIdAsync(pendente.Id, Arg.Any<CancellationToken>()).Returns(pendente);
        DocumentoAPublicar deOutraFase = DocumentoDaFase(Guid.CreateVersion7());

        (await _cenario.AbrirAsync(pendente.Id, _faseId)).Error!.Code.Should().Be(DocumentoAPublicarErrorCodes.NaoConfirmado);
        (await _cenario.AbrirAsync(Guid.CreateVersion7(), _faseId)).Error!.Code.Should().Be(DocumentoAPublicarErrorCodes.NaoEncontrado);
        (await _cenario.AbrirAsync(deOutraFase.Id, _faseId)).Error!.Code.Should().Be(DocumentoAPublicarErrorCodes.NaoEncontrado);

        await ExigirNadaRegistradoAsync();
    }

    private DocumentoAPublicar DocumentoDaFase(Guid faseId) =>
        _cenario.GravadoConfirmado(CenarioDoDocumentoAPublicar.PendenteDaFase(_cenario.ProcessoId, faseId));

    private DocumentoAPublicar DocumentoSemFase(FinalidadeDoDocumento finalidade) =>
        _cenario.GravadoConfirmado(DocumentoAPublicar.IniciarPendente(
            _cenario.ProcessoId, finalidade, "arquivo", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!);

    // Os registros são os que a política de registro grava a partir do que o serviço pediu.
    private void ExigirRegistro(DocumentoAPublicar documento, PermissaoSelecao permissao, ClassificacaoDeProtecao classe)
    {
        object?[] pedido = _cenario.Decisoes.Verificador.ReceivedCalls()
            .Single(static c => c.GetMethodInfo().Name == nameof(IVerificadorDeAcesso.RegistrarParaCadaAsync)).GetArguments();

        RegistroDecisaoAcesso registro = PoliticaDeRegistroDeAcesso
            .PorResource((DecisaoPermitida)pedido[0]!, (string)pedido[1]!, (IReadOnlyCollection<Guid>)pedido[2]!, (bool)pedido[3]!)
            .Should().ContainSingle().Which;

        (registro.ResourceTipo, registro.ResourceId, registro.InscricaoId).Should().Be(("documento-a-publicar", (Guid?)documento.Id, (Guid?)null));
        (registro.Permissao, registro.Sensibilidade).Should().Be((permissao.Codigo, ValoresCanonicos.De(classe)));
    }

    private async Task ExigirNadaRegistradoAsync()
    {
        await _cenario.Decisoes.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
        await _cenario.Decisoes.Verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }

    private async Task ExigirSemEnderecoAsync() =>
        await _cenario.Verificados.DidNotReceiveWithAnyArgs().GerarUrlDeLeituraAsync(default!, default!, default, default);
}
