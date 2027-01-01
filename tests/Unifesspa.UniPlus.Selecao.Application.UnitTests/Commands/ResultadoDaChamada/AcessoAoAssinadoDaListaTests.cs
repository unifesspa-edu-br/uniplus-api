namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed partial class AcessoAListaDaChamadaTests
{
    private DocumentoAPublicar? _assinado;

    [Fact(DisplayName = "Com as três permissões, a leitura é registrada em cada inscrição do arquivo, com a de dados sensíveis, antes de emitir o endereço do assinado")]
    public async Task AbrirAssinado_ComAsPermissoes_RegistraCadaInscricaoEEmiteOEndereco()
    {
        Guid[] inscricoes = [Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7()];
        Preparar();
        ConfirmarAssinado(inscricoes);

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAssinadoAsync();

        acesso.Value.Should().Be(new AcessoDocumentoAPublicarDto(new(Endereco),
            _cenario.Chamadas.Agora.Add(ObterAcessoDocumentoAPublicarQueryHandler.TtlLeitura)));
        await VerificarRegistroEEnderecoAssinadoAsync(inscricoes);
    }

    private async Task VerificarRegistroEEnderecoAssinadoAsync(Guid[] inscricoes)
    {
        await _conta.Verificador.ReceivedWithAnyArgs(1).RegistrarParaCadaAsync(default!, default!, default!, default, default);
        await _conta.RegistrouCadaInscricaoComAsync(Sensiveis, inscricoes);
        await _armazenamento.Received(1).GerarUrlDeLeituraAsync(_assinado!.ObjectKeyConfirmado!, "lista.pdf",
            ObterAcessoDocumentoAPublicarQueryHandler.TtlLeitura, Arg.Any<CancellationToken>());
        await _armazenamento.ReceivedWithAnyArgs(1).GerarUrlDeLeituraAsync(default!, default!, default, default);
        Received.InOrder(() =>
        {
            _ = _conta.Verificador.RegistrarParaCadaAsync(
                Arg.Any<DecisaoPermitida>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
            _ = _armazenamento.GerarUrlDeLeituraAsync(Arg.Any<string>(), "lista.pdf", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "O assinado já usado no ato continua abrindo, com o registro das inscrições")]
    public async Task AbrirAssinado_PublicadoNoAto_Abre()
    {
        Preparar();
        Guid[] inscricoes = [Guid.CreateVersion7()];
        DocumentoAPublicar assinado = ConfirmarAssinado(inscricoes);
        _cenario.Chamadas.Atos.ListarDocumentosJaUsadosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Any<CancellationToken>()).Returns(new HashSet<Guid> { assinado.Id });

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAssinadoAsync();

        acesso.Value!.Url.Should().Be(new Uri(Endereco));
        await _conta.Verificador.ReceivedWithAnyArgs(1).RegistrarParaCadaAsync(default!, default!, default!, default, default);
        await _conta.RegistrouCadaInscricaoComAsync(Sensiveis, inscricoes);
    }

    [Fact(DisplayName = "Sem a permissão de publicar, a recusa é a do resultado não encontrado, sem ler o documento nem emitir o endereço")]
    public async Task AbrirAssinado_SemPublicar_RecusaSemLerODocumento()
    {
        Preparar();
        ConfirmarAssinado([Guid.CreateVersion7()]);
        _cenario.PermitirNaUnidade(UnidadesDeTeste.Ceps);

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAssinadoAsync();

        acesso.Error!.Code.Should().Be(ResultadoDaChamadaErrorCodes.NaoEncontrado);
        await _cenario.Chamadas.Documentos.DidNotReceiveWithAnyArgs().ObterDaChamadaAsync(default, default, default!, default, default);
        await NaoDeveRegistrarNemEmitirAssinadoAsync();
    }

    [Fact(DisplayName = "Sem a permissão de dados identificadores, a recusa é a do processo não encontrado, a negativa é registrada e o documento não é lido")]
    public async Task AbrirAssinado_SemIdentificadores_RecusaSemLerODocumento()
    {
        Preparar();
        ConfirmarAssinado([Guid.CreateVersion7()]);
        _conta.Retirar(PermissaoSelecao.DadosIdentificadoresConsultar);

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAssinadoAsync();

        acesso.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        _conta.DecisoesRegistradas().Should().ContainSingle().Which.Should().BeOfType<DecisaoNegada>()
            .Which.Requisito.Permissao.Should().Be(Identificadores);
        await _cenario.Chamadas.Documentos.DidNotReceiveWithAnyArgs().ObterDaChamadaAsync(default, default, default!, default, default);
        await NaoDeveRegistrarNemEmitirAssinadoAsync();
    }

    [Fact(DisplayName = "Sem a permissão de dados sensíveis, a recusa é a do processo não encontrado, a negativa é registrada e o documento não é lido")]
    public async Task AbrirAssinado_SemSensiveis_RecusaSemLerODocumento()
    {
        Preparar();
        ConfirmarAssinado([Guid.CreateVersion7()]);
        _conta.Retirar(PermissaoSelecao.DadosSensiveisConsultar);

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAssinadoAsync();

        acesso.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        _conta.DecisoesRegistradas().Should().ContainSingle().Which.Should().BeOfType<DecisaoNegada>()
            .Which.Requisito.Permissao.Should().Be(Sensiveis);
        await _cenario.Chamadas.Documentos.DidNotReceiveWithAnyArgs().ObterDaChamadaAsync(default, default, default!, default, default);
        await NaoDeveRegistrarNemEmitirAssinadoAsync();
    }

    [Fact(DisplayName = "Quem está inscrito no processo é recusado, sem registro de leitura nem endereço do assinado")]
    public async Task AbrirAssinado_Inscrito_RecusaSemEmitirOEndereco()
    {
        Preparar();
        ConfirmarAssinado([Guid.CreateVersion7()]);
        _conta.InscritaNoProcesso();

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAssinadoAsync();

        acesso.Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.ImpedidoPorInscricaoNoProcesso);
        await NaoDeveRegistrarNemEmitirAssinadoAsync();
    }

    [Fact(DisplayName = "O documento de outra chamada é recusado como resultado não encontrado, sem emitir endereço do assinado")]
    public async Task AbrirAssinado_DocumentoDeOutraChamada_RecusaSemEmitirOEndereco()
    {
        Preparar();
        ConfirmarAssinado([Guid.CreateVersion7()]);
        ChamadaPublicadaView outra = _cenario.Chamadas.Chamar(_versao, numero: 2);

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAssinadoAsync(chamadaId: outra.ChamadaId);

        acesso.Error!.Code.Should().Be(ResultadoDaChamadaErrorCodes.NaoEncontrado);
        await NaoDeveRegistrarNemEmitirAssinadoAsync();
    }

    [Fact(DisplayName = "O arquivo que não é o PDF do documento é recusado como processo não encontrado, sem emitir endereço")]
    public async Task AbrirAssinado_Planilha_RecusaSemEmitirOEndereco()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        Guid planilhaId = _documento.Arquivos.Single(static arquivo => arquivo.Formato == FormatoDeDocumento.Ods).Id;

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAssinadoAsync(arquivoId: planilhaId);

        acesso.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        await NaoDeveRegistrarNemEmitirAssinadoAsync();
    }

    [Fact(DisplayName = "O envio de outro PDF não abre por esta lista, mesmo confirmado")]
    public async Task AbrirAssinado_EnvioDeOutroPdf_NaoEncontrado()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        DocumentoAPublicar outro = Gravado("outro.pdf", FormatoDeDocumento.Pdf);
        _assinado = DocumentoAPublicar.IniciarAssinado(outro, Relogio(), TimeSpan.FromMinutes(15));
        _cenario.Documentos.ObterPorIdAsync(_assinado.Id, Arg.Any<CancellationToken>()).Returns(_assinado);

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAssinadoAsync(assinadoId: _assinado.Id);

        acesso.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        await NaoDeveRegistrarNemEmitirAssinadoAsync();
    }

    [Fact(DisplayName = "O envio inexistente é recusado como processo não encontrado, sem emitir endereço")]
    public async Task AbrirAssinado_Inexistente_NaoEncontrado()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAssinadoAsync(assinadoId: Guid.CreateVersion7());

        acesso.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        await NaoDeveRegistrarNemEmitirAssinadoAsync();
    }

    [Fact(DisplayName = "O envio ainda não confirmado não abre, e nada é registrado")]
    public async Task AbrirAssinado_NaoConfirmado_RecusaSemRegistrar()
    {
        Preparar();
        Concluir([Guid.CreateVersion7()]);
        _assinado = DocumentoAPublicar.IniciarAssinado(_pdf, Relogio(), TimeSpan.FromMinutes(15));
        _cenario.Documentos.ObterPorIdAsync(_assinado.Id, Arg.Any<CancellationToken>()).Returns(_assinado);
        _cenario.Documentos.ListarAssinadosDosArquivosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<DocumentoAPublicar>>([_assinado]));

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAssinadoAsync(assinadoId: _assinado.Id);

        acesso.Error!.Code.Should().Be(DocumentoAPublicarErrorCodes.NaoConfirmado);
        await NaoDeveRegistrarNemEmitirAssinadoAsync();
    }

    [Fact(DisplayName = "O documento substituído não abre o assinado, e nada é registrado")]
    public async Task AbrirAssinado_DocumentoSubstituido_DocumentoNaoGerado()
    {
        Preparar();
        ConfirmarAssinado([Guid.CreateVersion7()]);
        _documento.EncerrarPorNovaEmissao(_cenario.Chamadas.Agora.AddMinutes(1));

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAssinadoAsync();

        acesso.Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado);
        await NaoDeveRegistrarNemEmitirAssinadoAsync();
    }

    [Fact(DisplayName = "O assinado que não está mais disponível não abre, e nada é registrado")]
    public async Task AbrirAssinado_ArquivoApagado_RecusaSemRegistrar()
    {
        Preparar();
        ConfirmarAssinado([Guid.CreateVersion7()]);
        _cenario.Chamadas.Atos.ListarDocumentosJaUsadosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Any<CancellationToken>()).Returns(new HashSet<Guid> { Guid.CreateVersion7() });

        Result<AcessoDocumentoAPublicarDto> acesso = await AbrirAssinadoAsync();

        acesso.Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.ArquivoApagado);
        await NaoDeveRegistrarNemEmitirAssinadoAsync();
    }

    [Fact(DisplayName = "Quando o registro da leitura falha, a falha segue e o endereço do assinado não é emitido")]
    public async Task AbrirAssinado_RegistroFalha_NaoEmiteOEndereco()
    {
        Preparar();
        ConfirmarAssinado([Guid.CreateVersion7()]);
        _conta.Verificador.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(),
            Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new RegistroDeAcessoNaoGravadoException());

        await FluentActions.Awaiting(() => AbrirAssinadoAsync()).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();

        await _armazenamento.DidNotReceiveWithAnyArgs().GerarUrlDeLeituraAsync(default!, default!, default, default);
    }

    private DocumentoAPublicar ConfirmarAssinado(Guid[] inscricoes)
    {
        Concluir(inscricoes);
        DocumentoAPublicar assinado = DocumentoAPublicar.IniciarAssinado(_pdf, Relogio(), TimeSpan.FromMinutes(15));
        assinado.EnviarParaVerificacao("\"etag\"").IsSuccess.Should().BeTrue();
        assinado.RegistrarVerificado(100, new string('e', 64), _cenario.Chamadas.Agora, assinado.ChaveDefinitivaPrevista, true)
            .Should().BeTrue();
        _assinado = assinado;
        _cenario.Documentos.ObterPorIdAsync(assinado.Id, Arg.Any<CancellationToken>()).Returns(assinado);
        _cenario.Documentos.ListarAssinadosDosArquivosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(),
            Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<DocumentoAPublicar>>([assinado]));
        return assinado;
    }

    private DocumentoDoItemQueRecebeAssinatura Pdfs() => new(Consulta(), _cenario.Documentos, _cenario.Chamadas.Vigentes,
        new LeituraDoResultadoPublicado(_cenario.Chamadas.Ciclos, _cenario.PublicacoesDoCalculo), Relogio(), ConferenciaDoDocumento());

    private ConferenciaDoDocumentoNaPublicacao ConferenciaDoDocumento() =>
        new(new ConferenciaDosDadosDoDocumento(Substitute.For<ILeituraNoMesmoInstante>(),
            new OrigensDoDocumento(new OrigemDeTeste([]), new OrigemDeTeste([]))), _cenario.Documentos);

    private AberturaDoAssinadoDaLista AberturaDoAssinado()
    {
        AberturaDoAssinadoDoResultado assinados = new(Pdfs(), _cenario.Documentos,
            new(_cenario.Chamadas.Atos, _cenario.Documentos));
        return new(Lista(), new(Lista(), Pdfs()), new(_conta.Verificador), assinados, _armazenamento, Relogio());
    }

    private Task<Result<AcessoDocumentoAPublicarDto>> AbrirAssinadoAsync(
        Guid? chamadaId = null, Guid? arquivoId = null, Guid? assinadoId = null) =>
        ObterAcessoAoAssinadoDaListaQueryHandler.Handle(
            new(new(_cenario.ProcessoId, _cenario.Habilitacao.Id, chamadaId ?? _chamada.ChamadaId, _cenario.ProdutoId, _documento.Id),
                arquivoId ?? _arquivoId ?? Guid.CreateVersion7(), assinadoId ?? _assinado?.Id ?? Guid.CreateVersion7()),
            AberturaDoAssinado(), CancellationToken.None);

    private async Task NaoDeveRegistrarNemEmitirAssinadoAsync()
    {
        await _conta.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
        await _armazenamento.DidNotReceiveWithAnyArgs().GerarUrlDeLeituraAsync(default!, default!, default, default);
    }
}
