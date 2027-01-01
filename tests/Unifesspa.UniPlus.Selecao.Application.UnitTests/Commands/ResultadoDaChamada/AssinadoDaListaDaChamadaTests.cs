namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Contratos;

/// <summary>Recebe o PDF assinado da lista do resultado da chamada.</summary>
public sealed class AssinadoDaListaDaChamadaTests
{
    private const string Endereco = "https://armazenamento.exemplo/lista.pdf?assinatura=ficticia";
    private const string ETag = "\"9bb58f26192e4ba00f01e2e7b136bbd8\"";

    private readonly CenarioDaPublicacaoDoResultadoDaChamada _cenario = new();
    private readonly OrigemDeTeste _origem = new([]);
    private readonly IArmazenamentoDosArquivosVerificados _armazenamento = Substitute.For<IArmazenamentoDosArquivosVerificados>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private VersaoConfiguracao _versao = null!;
    private ChamadaPublicadaView _chamada = null!;
    private DocumentoDoResultado _documento = null!;
    private DocumentoAPublicar _pdf = null!;
    private DocumentoAPublicar? _assinado;
    private Guid? _arquivoId;
    private Guid? _planilhaId;

    public AssinadoDaListaDaChamadaTests()
    {
        _armazenamento.GerarUrlDeEnvioAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Endereco);
    }

    [Fact(DisplayName = "O envio grava um pendente ligado ao PDF gerado da lista, com o nome dele, e devolve o endereço de envio")]
    public async Task Iniciar_DocumentoPronto_GravaOPendenteLigadoAoGerado()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        DocumentoAPublicar? gravado = null;
        await _cenario.Documentos.AdicionarAsync(Arg.Do<DocumentoAPublicar>(documento => gravado = documento), Arg.Any<CancellationToken>());

        Result<IniciarEnvioDoAssinadoDto> envio = await IniciarAsync();

        await VerificarEnvioGravadoAsync(gravado!, envio);
    }

    private async Task VerificarEnvioGravadoAsync(DocumentoAPublicar gravado, Result<IniciarEnvioDoAssinadoDto> envio)
    {
        gravado.ArquivoGeradoId.Should().Be(_pdf.Id);
        gravado.NomeArquivo.Should().Be("lista.pdf");
        gravado.Finalidade.Should().Be(FinalidadeDoDocumento.ListaAssinada);
        envio.Value.Should().Be(new IniciarEnvioDoAssinadoDto(gravado.Id, new Uri(Endereco), "application/pdf", gravado.ExpiraEm));
        await _cenario.Documentos.Received(1).AdicionarAsync(gravado, Arg.Any<CancellationToken>());
        await _cenario.Documentos.ReceivedWithAnyArgs(1).AdicionarAsync(default!, default);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.ReceivedWithAnyArgs(1).SalvarAlteracoesAsync(default);
    }

    [Theory(DisplayName = "O processo é travado antes da leitura do documento, ao iniciar e ao confirmar")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Envio_AntesDeLerDocumento_TravaProcesso(bool confirmar)
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        DocumentoAPublicar? assinado = confirmar ? await PendenteAsync() : null;
        if (confirmar) LimparChamadas();
        if (assinado is not null) await ConfirmarAsync(assinado.Id);
        else await IniciarAsync();
        Received.InOrder(() =>
        {
            _ = _cenario.Chamadas.Processos.TravarParaCalcularAClassificacaoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
            _ = _cenario.Chamadas.Documentos.ObterDaChamadaAsync(_cenario.ProcessoId, _chamada.ChamadaId, Chave(), _documento.Id,
                Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "O documento substituído não recebe o assinado, e nada é gravado")]
    public async Task Iniciar_DocumentoSubstituido_Recusa()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        _documento.EncerrarPorNovaEmissao(_cenario.Chamadas.Agora.AddMinutes(1));

        Result<IniciarEnvioDoAssinadoDto> envio = await IniciarAsync();

        envio.Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado);
        await NaoDeveGravarAsync();
    }

    [Fact(DisplayName = "A planilha da lista não recebe assinatura, e nada é gravado")]
    public async Task Iniciar_Planilha_RecusaNaoEncontrado()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);

        Result<IniciarEnvioDoAssinadoDto> envio = await IniciarAsync(arquivoId: _planilhaId);

        envio.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        await NaoDeveGravarAsync();
    }

    [Fact(DisplayName = "O arquivo que não é do documento é recusado como processo não encontrado, e nada é gravado")]
    public async Task Iniciar_ArquivoDeOutroDocumento_RecusaNaoEncontrado()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);

        Result<IniciarEnvioDoAssinadoDto> envio = await IniciarAsync(arquivoId: Guid.CreateVersion7());

        envio.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        await NaoDeveGravarAsync();
    }

    [Fact(DisplayName = "O documento de outra chamada é recusado como resultado não encontrado, sem gravar")]
    public async Task Iniciar_DocumentoDeOutraChamada_RecusaNaoEncontrado()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        ChamadaPublicadaView outra = _cenario.Chamadas.Chamar(_versao, numero: 2);

        Result<IniciarEnvioDoAssinadoDto> envio = await IniciarAsync(chamadaId: outra.ChamadaId);

        envio.Error!.Code.Should().Be(ResultadoDaChamadaErrorCodes.NaoEncontrado);
        await NaoDeveGravarAsync();
    }

    [Fact(DisplayName = "Sem a permissão de publicar na unidade, a recusa é a do resultado não encontrado, sem gravar")]
    public async Task Iniciar_SemPermissaoNaFase_RecusaNaoEncontrado()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        _cenario.PermitirNaUnidade(UnidadesDeTeste.Ceps);

        Result<IniciarEnvioDoAssinadoDto> envio = await IniciarAsync();

        envio.Error!.Code.Should().Be(ResultadoDaChamadaErrorCodes.NaoEncontrado);
        await NaoDeveGravarAsync();
    }

    [Fact(DisplayName = "Com o resultado do item publicado, o envio é recusado e nada é gravado")]
    public async Task Iniciar_ResultadoPublicado_Recusa()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        _cenario.Chamadas.PublicarResultado(_cenario.Habilitacao, _chamada);

        Result<IniciarEnvioDoAssinadoDto> envio = await IniciarAsync();

        envio.Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.ResultadoJaPublicado);
        await NaoDeveGravarAsync();
    }

    [Fact(DisplayName = "A confirmação põe o envio em verificação e pede a comparação com o PDF gerado")]
    public async Task Confirmar_EnvioDoPdf_PedeAComparacaoComOGerado()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);

        (Result<AssinadoDoResultadoDto> resposta, IEnumerable<object> mensagens) = await ConfirmarDoPendenteAsync();

        resposta.Value!.Situacao.Codigo.Should().Be("EM_VERIFICACAO");
        object[] pedidas = [.. mensagens];
        pedidas.OfType<PedidoDeVerificacaoDeArquivo>().Should().ContainSingle()
            .Which.InicioEsperado.Should().Be(new InicioEsperado(_pdf.TamanhoBytes!.Value, _pdf.HashSha256!));
        pedidas.OfType<ConferirVerificacaoDoDocumentoAPublicar>().Should().ContainSingle();
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.ReceivedWithAnyArgs(1).SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "O envio de outro PDF não é alcançado pela rota desta lista, e continua pendente")]
    public async Task Confirmar_EnvioDeOutroPdf_NaoEncontrado()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        DocumentoAPublicar outro = Gravado("outro.pdf", FormatoDeDocumento.Pdf);
        DocumentoAPublicar assinado = DocumentoAPublicar.IniciarAssinado(outro, Relogio(), TimeSpan.FromMinutes(15));
        _cenario.Documentos.ObterParaMutacaoAsync(assinado.Id, Arg.Any<CancellationToken>()).Returns(assinado);

        (Result<AssinadoDoResultadoDto> resposta, IEnumerable<object> mensagens) = await ConfirmarAsync(assinado.Id);

        resposta.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        mensagens.Should().BeEmpty();
        assinado.Situacao.Should().Be(StatusArquivoEnviado.Pendente);
        await NaoDeveGravarAsync();
    }

    [Fact(DisplayName = "Depois de publicado o resultado, a confirmação é recusada e o envio continua pendente")]
    public async Task Confirmar_ResultadoPublicado_Recusa()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        DocumentoAPublicar assinado = await PendenteAsync();
        _cenario.Chamadas.PublicarResultado(_cenario.Habilitacao, _chamada);
        LimparChamadas();

        (Result<AssinadoDoResultadoDto> resposta, IEnumerable<object> mensagens) = await ConfirmarAsync(assinado.Id);

        resposta.Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.ResultadoJaPublicado);
        mensagens.Should().BeEmpty();
        assinado.Situacao.Should().Be(StatusArquivoEnviado.Pendente);
        await NaoDeveGravarAsync();
    }

    [Fact(DisplayName = "O documento substituído não recebe confirmação, e o envio continua pendente")]
    public async Task Confirmar_DocumentoSubstituido_Recusa()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        DocumentoAPublicar assinado = await PendenteAsync();
        _documento.EncerrarPorNovaEmissao(_cenario.Chamadas.Agora.AddMinutes(1));
        LimparChamadas();

        (Result<AssinadoDoResultadoDto> resposta, IEnumerable<object> mensagens) = await ConfirmarAsync(assinado.Id);

        resposta.Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado);
        mensagens.Should().BeEmpty();
        assinado.Situacao.Should().Be(StatusArquivoEnviado.Pendente);
        await NaoDeveGravarAsync();
    }

    [Fact(DisplayName = "A confirmação sem ETag válido é recusada, e o envio continua pendente")]
    public async Task Confirmar_SemETagValido_Recusa()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        DocumentoAPublicar assinado = await PendenteAsync();
        LimparChamadas();

        (Result<AssinadoDoResultadoDto> resposta, IEnumerable<object> mensagens) = await ConfirmarAsync(assinado.Id, etag: " ");

        resposta.IsFailure.Should().BeTrue();
        resposta.Errors.Should().NotBeEmpty();
        mensagens.Should().BeEmpty();
        assinado.Situacao.Should().Be(StatusArquivoEnviado.Pendente);
        await NaoDeveGravarAsync();
    }

    private void Preparar()
    {
        _versao = _cenario.PublicarVersao();
        _chamada = _cenario.Chamadas.Chamar(_versao);
        _documento = DocumentoDoResultado.Pedir(OcorrenciaDoItemDoEdital.Criar(_cenario.ProcessoId, Chave(), 1),
            new ChamadaDeOrigem(_chamada.ChamadaId), _versao.Id,
            ResumoDoDocumento.ComAssinantes(_origem.Resumo, OrigemDeTeste.Assinantes.Aptos),
            new("conta-ficticia", "Pessoa fictícia", _cenario.Chamadas.Agora), _cenario.Chamadas.Agora.AddHours(1),
            OrigemDeTeste.Assinantes);
        _cenario.Chamadas.Documentos.ObterDaChamadaAsync(_cenario.ProcessoId, _chamada.ChamadaId, Chave(), _documento.Id,
            Arg.Any<CancellationToken>()).Returns(_documento);
    }

    private void Concluir(Guid[] inscricoes)
    {
        _pdf = Gravado("lista.pdf", FormatoDeDocumento.Pdf);
        DocumentoAPublicar ods = Gravado("lista.ods", FormatoDeDocumento.Ods);
        _documento.Concluir([new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, _pdf, inscricoes),
            new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, ods, inscricoes)], _cenario.Chamadas.Agora);
        _arquivoId = _documento.Arquivos.Single(static arquivo => arquivo.Formato == FormatoDeDocumento.Pdf).Id;
        _planilhaId = _documento.Arquivos.Single(static arquivo => arquivo.Formato == FormatoDeDocumento.Ods).Id;
        _cenario.Documentos.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => new[] { _pdf, ods }.Where(arquivo => pedido.ArgAt<IReadOnlyCollection<Guid>>(1).Contains(arquivo.Id)).ToArray());
        _cenario.Documentos.ObterPorIdAsync(_pdf.Id, Arg.Any<CancellationToken>()).Returns(_pdf);
    }

    private DocumentoAPublicar Gravado(string nome, FormatoDeDocumento formato)
    {
        DocumentoAPublicar arquivo = DocumentoAPublicar.IniciarGerado(_cenario.ProcessoId, nome, formato, _cenario.Chamadas.Agora.AddHours(1));
        arquivo.RegistrarGerado(100, new string('d', 64), _cenario.Chamadas.Agora);
        return arquivo;
    }

    private async Task<DocumentoAPublicar> PendenteAsync()
    {
        _assinado = null;
        await _cenario.Documentos.AdicionarAsync(Arg.Do<DocumentoAPublicar>(documento => _assinado = documento), Arg.Any<CancellationToken>());
        Result<IniciarEnvioDoAssinadoDto> iniciado = await IniciarAsync();
        iniciado.IsSuccess.Should().BeTrue(iniciado.Error?.Message);
        _cenario.Documentos.ObterParaMutacaoAsync(_assinado!.Id, Arg.Any<CancellationToken>()).Returns(_assinado);
        return _assinado;
    }

    private async Task<(Result<AssinadoDoResultadoDto> Resposta, IEnumerable<object> Mensagens)> ConfirmarDoPendenteAsync()
    {
        DocumentoAPublicar assinado = await PendenteAsync();
        LimparChamadas();
        return await ConfirmarAsync(assinado.Id);
    }

    private void LimparChamadas()
    {
        _unitOfWork.ClearReceivedCalls();
        _cenario.Documentos.ClearReceivedCalls();
        _cenario.Chamadas.Processos.ClearReceivedCalls();
        _cenario.Chamadas.Documentos.ClearReceivedCalls();
    }

    private string Chave() => IdentidadeDoItemDoEdital.DaFase(_cenario.Habilitacao,
        _cenario.Habilitacao.Produtos.Single(produto => produto.Id == _cenario.ProdutoId)).Chave;

    private RelogioFixo Relogio() => new(_cenario.Chamadas.Agora);

    private ItemDaChamada Item() => new(_cenario.Chamadas.Chamadas, _cenario.Chamadas.Processos, _cenario.Chamadas.Codecs, Relogio());

    private AcessoAPublicacaoDaChamada Publicacao() => new(Item(), _cenario.Fases, _cenario.Chamadas.Verificador);

    private ConsultaDoDocumentoDoResultado Consulta() => new(_cenario.Chamadas.Vigentes, _cenario.Chamadas.Documentos, _cenario.Documentos,
        new(_cenario.Chamadas.Verificador), Relogio(), new(_cenario.Chamadas.Atos, _cenario.Documentos), _cenario.Chamadas.Calculos);

    private ConsultaDaListaDaChamada Lista() => new(Publicacao(), _cenario.Chamadas.Localizacao(), _cenario.Chamadas.Documentos, Consulta(),
        new(_cenario.Chamadas.Verificador), new EnvioDosConvocados(_cenario.Chamadas.Envios), Relogio());

    private ConferenciaDoDocumentoNaPublicacao ConferenciaDoDocumento() =>
        new(new ConferenciaDosDadosDoDocumento(Substitute.For<ILeituraNoMesmoInstante>(), new OrigensDoDocumento(_origem, _origem)),
            _cenario.Documentos);

    private DocumentoDoItemQueRecebeAssinatura Pdfs() => new(Consulta(), _cenario.Documentos, _cenario.Chamadas.Vigentes,
        new LeituraDoResultadoPublicado(_cenario.Chamadas.Ciclos, _cenario.PublicacoesDoCalculo), Relogio(), ConferenciaDoDocumento());

    private AssinadoDaListaDaChamada Assinado() => new(Lista(), Pdfs());

    private ConferenciaDoAssinadoDaChamada Conferencia() => new(_cenario.Chamadas.Ciclos, ConferenciaDoDocumento(), Relogio());

    private EnvioDaListaAssinada Envio() => new(_cenario.Documentos, _armazenamento, _unitOfWork, Relogio());

    private ObterListaDaChamadaQuery Query(Guid? chamadaId = null) => new(_cenario.ProcessoId, _cenario.Habilitacao.Id,
        chamadaId ?? _chamada.ChamadaId, _cenario.ProdutoId, _documento.Id);

    private Task<Result<IniciarEnvioDoAssinadoDto>> IniciarAsync(Guid? chamadaId = null, Guid? arquivoId = null) =>
        IniciarAssinadoDaListaCommandHandler.Handle(new(Query(chamadaId), arquivoId ?? _arquivoId ?? Guid.CreateVersion7()),
            Assinado(), Conferencia(), Envio(), _cenario.Chamadas.Processos, CancellationToken.None);

    private Task<(Result<AssinadoDoResultadoDto> Resposta, IEnumerable<object> Mensagens)> ConfirmarAsync(
        Guid assinadoId, string? etag = ETag) =>
        ConfirmarAssinadoDaListaCommandHandler.Handle(new(Query(), _arquivoId ?? Guid.CreateVersion7(), assinadoId, etag),
            Assinado(), Conferencia(), Envio(), _cenario.Chamadas.Processos, CancellationToken.None);

    private async Task NaoDeveGravarAsync()
    {
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }
}
