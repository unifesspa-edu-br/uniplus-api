namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O acesso de leitura ao arquivo do próprio candidato: só o verificado, só do dono, com nome genérico.</summary>
public sealed class ObterAcessoDoArquivoDoCandidatoQueryHandlerTests
{
    private static readonly Guid ProcessoId = Guid.CreateVersion7();

    private readonly IConsultasDaInscricaoDoDono _consultas = Substitute.For<IConsultasDaInscricaoDoDono, IInscricaoRepository>();
    private IInscricaoRepository Inscricoes => (IInscricaoRepository)_consultas;
    private readonly IDocumentoDaInscricaoRepository _documentos = Substitute.For<IDocumentoDaInscricaoRepository>();
    private readonly IArquivoDoCandidatoStorage _storage = Substitute.For<IArquivoDoCandidatoStorage>();
    private readonly Inscricao _inscricao;
    private readonly DocumentoExigido _laudo;

    public ObterAcessoDoArquivoDoCandidatoQueryHandlerTests()
    {
        _inscricao = Inscricao.Iniciar(ProcessoId, PersonasDeTeste.KevinCarvalho, "conta-1", "https://issuer", Guid.CreateVersion7(), RespostasAdmitidasDeTeste.ComFormularioDoCpf()).Value!;
        Inscricoes.ObterPorIdAsync(_inscricao.Id, Arg.Any<CancellationToken>()).Returns(_inscricao);
        _laudo = DocumentoExigidoDeTeste.Novo()
            .ComTipo("LAUDO", "Laudo médico", "SAUDE")
            .Facultativa()
            .ComFormatos(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!)
            .Criar().Value!;
        _storage.GerarUrlLeituraAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns("https://armazenamento.exemplo/leitura");
    }

    private readonly Dictionary<Guid, List<ArquivoDaApresentacao>> _arquivosPorInscricao = [];
    private readonly Dictionary<Guid, List<ApresentacaoDeDocumento>> _apresentacoesPorInscricao = [];

    private ArquivoDaApresentacao Arquivo(Guid inscricaoId, Action<ArquivoDaApresentacao>? estado = null)
    {
        ApresentacaoDeDocumento apresentacao = ApresentacaoDeDocumento.Criar(inscricaoId, Guid.NewGuid(), _laudo, null, null).Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DoPreenchimento(apresentacao.Id), inscricaoId, _laudo, "application/pdf", 1024, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("\"etag\"", TimeProvider.System);
        estado?.Invoke(arquivo);
        _documentos.ObterArquivoAsync(arquivo.Id, Arg.Any<CancellationToken>()).Returns(arquivo);
        if (inscricaoId == _inscricao.Id) _consultas.ExisteArquivoDoDonoAsync(arquivo.Id, ProcessoId, _inscricao.Titular.Cpf, "conta-1", Arg.Any<CancellationToken>()).Returns(true);
        ListarNaInscricao(inscricaoId, arquivo, apresentacao);
        return arquivo;
    }

    private void ListarNaInscricao(Guid inscricaoId, ArquivoDaApresentacao arquivo, ApresentacaoDeDocumento apresentacao)
    {
        if (!_arquivosPorInscricao.TryGetValue(inscricaoId, out List<ArquivoDaApresentacao>? arquivos))
        {
            _arquivosPorInscricao[inscricaoId] = arquivos = [];
            _apresentacoesPorInscricao[inscricaoId] = [];
        }

        arquivos.Add(arquivo);
        _apresentacoesPorInscricao[inscricaoId].Add(apresentacao);
        _documentos.ListarArquivosDaInscricaoAsync(inscricaoId, Arg.Any<CancellationToken>()).Returns([.. arquivos]);
        _documentos.ListarApresentacoesDaInscricaoAsync(inscricaoId, Arg.Any<CancellationToken>()).Returns([.. _apresentacoesPorInscricao[inscricaoId]]);
    }

    private Task<Result<AcessoArquivoDoCandidatoDto>> Acessar(Guid arquivoId, string contaId = "conta-1", Guid? processoId = null, string? cpf = null)
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Cpf.Returns(cpf ?? PersonasDeTeste.KevinCarvalho.Valor);
        usuario.UserId.Returns(contaId);
        return ObterAcessoDoArquivoDoCandidatoQueryHandler.Handle(
            new ObterAcessoDoArquivoDoCandidatoQuery(processoId ?? ProcessoId, arquivoId),
            Acesso(usuario),
            new EmissaoDoAcessoAoArquivo(new DocumentosEnviadosDaInscricao(_documentos, NSubstitute.Substitute.For<Unifesspa.UniPlus.Selecao.Domain.Interfaces.ICorrecaoPendenteRepository>(), new CenarioDosDocumentosDaInscricaoDeTeste().ResolverPermissao()), _storage, new RelogioFixo(DateTimeOffset.UnixEpoch)),
            usuario,
            NullLogger.Instance,
            CancellationToken.None);
    }

    private AcessoAoDocumentoDaInscricao Acesso(IUserContext usuario) =>
        new(_consultas, _documentos, usuario,
            new PeriodoDaInscricaoResolver(Substitute.For<IProcessoSeletivoRepository>(),
                Substitute.For<IRegistroCodecsEnvelope>(), DivulgacaoDeTeste.Fuso()), DivulgacaoDeTeste.Relogio, new InscricaoDoDono(_consultas, usuario));

    [Fact(DisplayName = "O arquivo verificado do dono devolve a URL assinada na chave definitiva, com o nome de download que a listagem informa")]
    public async Task Verificado_DoDono_DevolveAUrl()
    {
        Arquivo(_inscricao.Id, a => a.RegistrarVerificado(1024, "aaaaaaaa" + new string('0', 56), FormatoPermitido.Pdf));
        ArquivoDaApresentacao segundo = Arquivo(_inscricao.Id, a => a.RegistrarVerificado(1024, "bbbbbbbb" + new string('0', 56), FormatoPermitido.Pdf));

        Result<AcessoArquivoDoCandidatoDto> resultado = await Acessar(segundo.Id);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Url.Should().Be(new Uri("https://armazenamento.exemplo/leitura"));
        await _storage.Received(1).GerarUrlLeituraAsync(
            segundo.ChaveDefinitivaPrevista, "Arquivo 2 - Laudo médico - bbbbbbbb.pdf", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
        await _storage.DidNotReceiveWithAnyArgs().GerarUrlDeVisualizacaoAsync(default!, default!, default!, default, default);
    }

    [Fact(DisplayName = "O arquivo que some entre a busca e a releitura recebe a recusa de arquivo inexistente, e não um erro")]
    public async Task SomeNaReleitura_NaoEncontrado()
    {
        ArquivoDaApresentacao arquivo = Arquivo(_inscricao.Id, a => a.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf));
        _documentos.ListarArquivosDaInscricaoAsync(_inscricao.Id, Arg.Any<CancellationToken>()).Returns([]);

        Result<AcessoArquivoDoCandidatoDto> resultado = await Acessar(arquivo.Id);

        resultado.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoEncontrado);
        _storage.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "O arquivo de outra inscrição recebe a recusa de arquivo inexistente, sem chamar o armazenamento")]
    public async Task DeOutraInscricao_NaoEncontrado()
    {
        Inscricao deOutraPessoa = Inscricao.Iniciar(ProcessoId, PersonasDeTeste.KevinCarvalho, "conta-2", "https://issuer", Guid.CreateVersion7(), RespostasAdmitidasDeTeste.ComFormularioDoCpf()).Value!;
        Inscricoes.ObterPorIdAsync(deOutraPessoa.Id, Arg.Any<CancellationToken>()).Returns(deOutraPessoa);
        ArquivoDaApresentacao arquivo = Arquivo(deOutraPessoa.Id, a => a.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf));

        Result<AcessoArquivoDoCandidatoDto> resultado = await Acessar(arquivo.Id);

        resultado.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoEncontrado);
        _storage.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A mesma conta com outro CPF, ou o arquivo pedido por outro processo, recebe a recusa de arquivo inexistente")]
    public async Task CpfDivergenteOuOutroProcesso_NaoEncontrado()
    {
        ArquivoDaApresentacao arquivo = Arquivo(_inscricao.Id, a => a.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf));

        Result<AcessoArquivoDoCandidatoDto> outroCpf = await Acessar(arquivo.Id, cpf: PersonasDeTeste.FernandaDrumond.Valor);
        Result<AcessoArquivoDoCandidatoDto> outroProcesso = await Acessar(arquivo.Id, processoId: Guid.CreateVersion7());

        outroCpf.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoEncontrado);
        outroProcesso.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoEncontrado);
        _storage.ReceivedCalls().Should().BeEmpty();
    }

    [Theory(DisplayName = "O arquivo em verificação ou recusado não é verificado, e o armazenamento não é chamado")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NaoVerificado_Recusa(bool recusado)
    {
        ArquivoDaApresentacao arquivo = Arquivo(_inscricao.Id, a =>
        {
            if (recusado)
            {
                a.RegistrarRecusa(MotivoDeRecusaDoArquivo.PdfComSenha);
            }
        });

        Result<AcessoArquivoDoCandidatoDto> resultado = await Acessar(arquivo.Id);

        resultado.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoVerificado);
        _storage.ReceivedCalls().Should().BeEmpty();
    }
}
