namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>Envia, confirma e abre o PDF assinado da segunda parte da classificação.</summary>
public sealed class EnvioDoAssinadoDoResultadoTests
{
    private const string Endereco = "https://armazenamento.exemplo/lista.pdf?assinatura=ficticia";
    private const string ETag = "\"9bb58f26192e4ba00f01e2e7b136bbd8\"";

    private static readonly DateTimeOffset GeradoEm = CenarioDoDocumentoDoResultado.PedidoEm.AddMinutes(2);

    private readonly IArmazenamentoDosArquivosVerificados _armazenamento = Substitute.For<IArmazenamentoDosArquivosVerificados>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    public EnvioDoAssinadoDoResultadoTests()
    {
        _armazenamento.GerarUrlDeEnvioAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Endereco);
        _armazenamento.GerarUrlDeLeituraAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Endereco);
    }

    [Fact(DisplayName = "O envio grava um pendente ligado ao PDF gerado, com o nome dele, e devolve o endereço de envio")]
    public async Task Iniciar_DocumentoPronto_GravaOPendenteLigadoAoGerado()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        DocumentoAPublicar? gravado = null;
        await cenario.Arquivos.AdicionarAsync(Arg.Do<DocumentoAPublicar>(documento => gravado = documento), Arg.Any<CancellationToken>());

        Result<IniciarEnvioDoAssinadoDto> envio = await IniciarAsync(cenario);

        gravado!.ArquivoGeradoId.Should().Be(Gerado(cenario).Id);
        gravado.NomeArquivo.Should().Be("anexo-i-parte-2.pdf");
        gravado.Finalidade.Should().Be(FinalidadeDoDocumento.ListaAssinada);
        envio.Value.Should().Be(new IniciarEnvioDoAssinadoDto(gravado.Id, new Uri(Endereco), "application/pdf", gravado.ExpiraEm));
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O documento substituído não recebe o assinado, e nada é gravado")]
    public async Task Iniciar_DocumentoSubstituido_Recusa()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        cenario.Documento.EncerrarPorNovaEmissao(CenarioDoDocumentoDoResultado.PrazoAte);

        Result<IniciarEnvioDoAssinadoDto> envio = await IniciarAsync(cenario);

        envio.Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado);
        await NaoDeveGravarAsync(cenario);
    }

    [Fact(DisplayName = "A mudança na origem impede iniciar o envio e não grava o arquivo")]
    public async Task Iniciar_OrigemMudou_RecusaSemGravar()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        cenario.Origem.Atual = false;
        Result<IniciarEnvioDoAssinadoDto> resposta = await IniciarAsync(cenario);
        resposta.Error?.Code.Should().Be(PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado);
        await NaoDeveGravarAsync(cenario);
    }

    [Fact(DisplayName = "A mudança na origem impede confirmar o envio e mantém o arquivo pendente")]
    public async Task Confirmar_OrigemMudou_RecusaSemGravar()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        DocumentoAPublicar assinado = Enviado(cenario, Gerado(cenario));
        cenario.Origem.Atual = false;
        (Result<AssinadoDoResultadoDto> resposta, IEnumerable<object> mensagens) = await ConfirmarAsync(cenario, assinado.Id);
        resposta.Error?.Code.Should().Be(PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado);
        mensagens.Should().BeEmpty();
        assinado.Situacao.Should().Be(StatusArquivoEnviado.Pendente);
        await NaoDeveGravarAsync(cenario);
    }

    [Theory(DisplayName = "O processo é travado antes da leitura do documento")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Envio_AntesDeLerDocumento_TravaProcesso(bool confirmar)
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        DocumentoAPublicar assinado = Enviado(cenario, Gerado(cenario));
        if (confirmar) await ConfirmarAsync(cenario, assinado.Id);
        else await IniciarAsync(cenario);
        Received.InOrder(() =>
        {
            _ = cenario.Processos.TravarParaCalcularAClassificacaoAsync(cenario.ProcessoId, Arg.Any<CancellationToken>());
            _ = cenario.Documentos.ObterDeCalculoDoItemAsync(cenario.ProcessoId, Arg.Any<string>(), cenario.Documento.Id, Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "Com o resultado do item publicado, o envio é recusado")]
    public async Task Iniciar_ResultadoPublicado_Recusa()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        cenario.PublicarOResultado();

        Result<IniciarEnvioDoAssinadoDto> envio = await IniciarAsync(cenario);

        envio.Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.ResultadoJaPublicado);
        await NaoDeveGravarAsync(cenario);
    }

    [Fact(DisplayName = "Documento de outro item e arquivo que não é do documento recebem a recusa do processo não encontrado, antes de qualquer outra")]
    public async Task Iniciar_ForaDoDocumento_NaoEncontrado()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        cenario.PublicarOResultado();

        Result<IniciarEnvioDoAssinadoDto> outroItem = await IniciarAsync(cenario, cenario.OutroItem);
        Result<IniciarEnvioDoAssinadoDto> outroArquivo = await IniciarAsync(cenario, arquivoId: Guid.CreateVersion7());

        outroItem.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        outroArquivo.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        await NaoDeveGravarAsync(cenario);
    }

    [Fact(DisplayName = "A confirmação põe o envio em verificação e pede a comparação com o PDF gerado")]
    public async Task Confirmar_EnvioDoPdf_PedeAComparacaoComOGerado()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        DocumentoAPublicar gerado = Gerado(cenario);
        DocumentoAPublicar assinado = Enviado(cenario, gerado);

        (Result<AssinadoDoResultadoDto> resposta, IEnumerable<object> mensagens) = await ConfirmarAsync(cenario, assinado.Id);

        resposta.Value!.Situacao.Codigo.Should().Be("EM_VERIFICACAO");
        object[] pedidas = [.. mensagens];
        pedidas.OfType<PedidoDeVerificacaoDeArquivo>().Should().ContainSingle()
            .Which.InicioEsperado.Should().Be(new InicioEsperado(gerado.TamanhoBytes!.Value, gerado.HashSha256!));
        pedidas.OfType<ConferirVerificacaoDoDocumentoAPublicar>().Should().ContainSingle();
    }

    [Fact(DisplayName = "O envio de outro PDF do mesmo documento não é alcançado pela rota deste")]
    public async Task Confirmar_EnvioDeOutroPdf_NaoEncontrado()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        DocumentoAPublicar outraParte = cenario.ArquivosGerados.Single(static arquivo => arquivo.NomeArquivo == "anexo-i-parte-1.pdf");
        DocumentoAPublicar assinado = Enviado(cenario, outraParte);

        (Result<AssinadoDoResultadoDto> resposta, IEnumerable<object> mensagens) = await ConfirmarAsync(cenario, assinado.Id);

        resposta.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        mensagens.Should().BeEmpty();
        assinado.Situacao.Should().Be(StatusArquivoEnviado.Pendente);
    }

    [Fact(DisplayName = "Depois de publicado o resultado, a confirmação é recusada e o envio continua pendente")]
    public async Task Confirmar_ResultadoPublicado_Recusa()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        DocumentoAPublicar assinado = Enviado(cenario, Gerado(cenario));
        cenario.PublicarOResultado();

        (Result<AssinadoDoResultadoDto> resposta, IEnumerable<object> mensagens) = await ConfirmarAsync(cenario, assinado.Id);

        resposta.Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.ResultadoJaPublicado);
        mensagens.Should().BeEmpty();
        assinado.Situacao.Should().Be(StatusArquivoEnviado.Pendente);
    }

    [Fact(DisplayName = "A abertura do assinado registra a leitura de cada inscrição do arquivo antes de emitir o endereço")]
    public async Task Abrir_Confirmado_RegistraEEmiteOEndereco()
    {
        Guid[] inscricoes = [Guid.CreateVersion7(), Guid.CreateVersion7()];
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync(inscricoes);
        DocumentoAPublicar assinado = Confirmado(cenario, Gerado(cenario));
        DecisoesDeAcessoDeTeste conta = cenario.ContaComAsDuas();

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync(cenario, conta, assinado.Id);

        acesso.Value!.Url.Should().Be(new Uri(Endereco));
        await conta.RegistrouCadaInscricaoComAsync(PermissaoSelecao.DadosSensiveisConsultar.Codigo, inscricoes);
    }

    [Fact(DisplayName = "Quando o registro da leitura do assinado falha, a falha segue e o endereço não é emitido")]
    public async Task Abrir_RegistroFalha_NaoEmiteOEndereco()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        DocumentoAPublicar assinado = Confirmado(cenario, Gerado(cenario));
        DecisoesDeAcessoDeTeste conta = cenario.ContaComAsDuas();
        conta.Verificador.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(),
            Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new RegistroDeAcessoNaoGravadoException());

        await FluentActions.Awaiting(() => AbrirAsync(cenario, conta, assinado.Id)).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();

        await _armazenamento.DidNotReceiveWithAnyArgs().GerarUrlDeLeituraAsync(default!, default!, default, default);
    }

    [Fact(DisplayName = "O envio ainda não confirmado não se abre, e nada é registrado")]
    public async Task Abrir_Pendente_NaoConfirmado()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        DocumentoAPublicar assinado = Enviado(cenario, Gerado(cenario));
        DecisoesDeAcessoDeTeste conta = cenario.ContaComAsDuas();

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync(cenario, conta, assinado.Id);

        acesso.Error!.Code.Should().Be(DocumentoAPublicarErrorCodes.NaoConfirmado);
        await conta.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Fact(DisplayName = "Sem consultar os dados sensíveis, a abertura é recusada antes de ler o documento")]
    public async Task Abrir_SemDadosSensiveis_RecusaAntesDeLer()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        DocumentoAPublicar assinado = Confirmado(cenario, Gerado(cenario));
        DecisoesDeAcessoDeTeste conta = cenario.ContaComAsDuas();
        conta.NaUnidade(PermissaoSelecao.DadosSensiveisConsultar, Guid.CreateVersion7());

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAsync(cenario, conta, assinado.Id);

        acesso.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        await cenario.Documentos.DidNotReceiveWithAnyArgs().ObterDeCalculoDoItemAsync(default, default!, default, default);
    }

    [Fact(DisplayName = "O assinado de documento publicado continua disponível")]
    public async Task Abrir_AssinadoPublicado_Abre()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        DocumentoAPublicar assinado = Confirmado(cenario, Gerado(cenario));
        cenario.Arquivos.ListarAssinadosDosArquivosAsync(cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([assinado]);
        cenario.Atos.ListarDocumentosJaUsadosAsync(cenario.ProcessoId, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(assinado.Id)), Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { assinado.Id });
        (await AbrirAsync(cenario, cenario.ContaComAsDuas(), assinado.Id)).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Somente o assinado usado no ato abre entre dois assinados do mesmo PDF")]
    public async Task Abrir_DoisAssinadosComUmNoAto_RecusaOOutroSemRegistro()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        DocumentoAPublicar publicado = Confirmado(cenario, Gerado(cenario));
        DocumentoAPublicar outro = Confirmado(cenario, Gerado(cenario));
        cenario.Arquivos.ListarAssinadosDosArquivosAsync(cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([publicado, outro]);
        cenario.Atos.ListarDocumentosJaUsadosAsync(cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { publicado.Id });
        DecisoesDeAcessoDeTeste conta = cenario.ContaComAsDuas();
        (await AbrirAsync(cenario, conta, publicado.Id)).IsSuccess.Should().BeTrue();
        conta.Verificador.ClearReceivedCalls();
        (await AbrirAsync(cenario, conta, outro.Id)).Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.ArquivoApagado);
        await conta.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
        await _armazenamento.Received(1).GerarUrlDeLeituraAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O assinado que não foi usado é recusado quando o ato usa arquivos gerados")]
    public async Task Abrir_PublicadoPorArquivoGerado_RecusaAssinadoSemRegistro()
    {
        CenarioDoDocumentoDoResultado cenario = await ProntoAsync([Guid.CreateVersion7()]);
        DocumentoAPublicar assinado = Confirmado(cenario, Gerado(cenario));
        cenario.Arquivos.ListarAssinadosDosArquivosAsync(cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([assinado]);
        cenario.Atos.ListarDocumentosJaUsadosAsync(cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { Gerado(cenario).Id });
        DecisoesDeAcessoDeTeste conta = cenario.ContaComAsDuas();
        (await AbrirAsync(cenario, conta, assinado.Id)).Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.ArquivoApagado);
        await conta.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
        await _armazenamento.DidNotReceiveWithAnyArgs().GerarUrlDeLeituraAsync(default!, default!, default, default);
    }

    private static async Task<CenarioDoDocumentoDoResultado> ProntoAsync(Guid[] inscricoes)
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        cenario.Concluir(inscricoes);
        cenario.Relogio.SetUtcNow(GeradoEm.AddHours(1));
        return cenario;
    }

    private static DocumentoAPublicar Gerado(CenarioDoDocumentoDoResultado cenario) =>
        cenario.ArquivosGerados.Single(static arquivo => arquivo.NomeArquivo == "anexo-i-parte-2.pdf");

    private static Guid SegundaParte(CenarioDoDocumentoDoResultado cenario) =>
        cenario.Documento.Arquivos.SingleOrDefault(static arquivo => arquivo.Parte == 2)?.Id ?? Guid.CreateVersion7();

    private static DocumentoAPublicar Enviado(CenarioDoDocumentoDoResultado cenario, DocumentoAPublicar gerado)
    {
        DocumentoAPublicar assinado = DocumentoAPublicar.IniciarAssinado(gerado, cenario.Relogio, TimeSpan.FromMinutes(15));
        cenario.Arquivos.ObterParaMutacaoAsync(assinado.Id, Arg.Any<CancellationToken>()).Returns(assinado);
        cenario.Arquivos.ObterPorIdAsync(assinado.Id, Arg.Any<CancellationToken>()).Returns(assinado);
        cenario.Arquivos.ObterPorIdAsync(gerado.Id, Arg.Any<CancellationToken>()).Returns(gerado);
        return assinado;
    }

    private static DocumentoAPublicar Confirmado(CenarioDoDocumentoDoResultado cenario, DocumentoAPublicar gerado)
    {
        DocumentoAPublicar assinado = Enviado(cenario, gerado);
        assinado.EnviarParaVerificacao(ETag).IsSuccess.Should().BeTrue();
        assinado.RegistrarVerificado(
            2048, new string('e', 64), cenario.Relogio.GetUtcNow(), assinado.ChaveDefinitivaPrevista, comparadoComOGerado: true).Should().BeTrue();
        return assinado;
    }

    private EnvioDaListaAssinada Envio(CenarioDoDocumentoDoResultado cenario) =>
        new(cenario.Arquivos, _armazenamento, _unitOfWork, cenario.Relogio);

    private Task<Result<IniciarEnvioDoAssinadoDto>> IniciarAsync(
        CenarioDoDocumentoDoResultado cenario, ItemDaClassificacao? item = null, Guid? arquivoId = null) =>
        IniciarEnvioDoAssinadoCommandHandler.Handle(
            new(cenario.ProcessoId, item ?? cenario.Item, cenario.Documento.Id, arquivoId ?? SegundaParte(cenario)),
            cenario.DoItem(), Envio(cenario), cenario.Processos, CancellationToken.None);

    private Task<(Result<AssinadoDoResultadoDto> Resposta, IEnumerable<object> Mensagens)> ConfirmarAsync(
        CenarioDoDocumentoDoResultado cenario, Guid assinadoId) =>
        ConfirmarEnvioDoAssinadoCommandHandler.Handle(
            new(cenario.ProcessoId, cenario.Item, cenario.Documento.Id, SegundaParte(cenario), assinadoId, ETag),
            cenario.DoItem(), Envio(cenario), cenario.Processos, CancellationToken.None);

    private Task<Result<AcessoDocumentoAPublicarDto>> AbrirAsync(
        CenarioDoDocumentoDoResultado cenario, DecisoesDeAcessoDeTeste conta, Guid assinadoId) =>
        ObterAcessoAoAssinadoDoResultadoQueryHandler.Handle(
            new(cenario.ProcessoId, cenario.Item, cenario.Documento.Id, SegundaParte(cenario), assinadoId),
            new(conta.Verificador), new(cenario.DoItem(), cenario.Arquivos, cenario.Disponibilidade()), _armazenamento, cenario.Relogio, CancellationToken.None);

    private async Task NaoDeveGravarAsync(CenarioDoDocumentoDoResultado cenario)
    {
        await cenario.Arquivos.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }
}
