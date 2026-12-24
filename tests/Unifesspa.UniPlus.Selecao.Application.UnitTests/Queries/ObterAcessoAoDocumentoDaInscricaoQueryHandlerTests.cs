namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.InscricaoAdministrativa;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A abertura de documento pela consulta administrativa exige a consulta da inscrição na unidade dona do processo antes da
/// permissão da classificação do documento. A recusa não distingue o que não existe do que a pessoa não pode abrir.
/// </summary>
public sealed class ObterAcessoAoDocumentoDaInscricaoQueryHandlerTests
{
    private static readonly string CodigoDeConsultarInscricoes = PermissaoSelecao.InscricoesConsultar.Codigo;
    private static readonly string CodigoDaClasse = PermissaoSelecao.DocumentosSensiveisConsultar.Codigo;
    private static readonly string CodigoDoArquivoNaoEncontrado = AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado.Code;

    private readonly IArquivoDoCandidatoStorage _storage = Substitute.For<IArquivoDoCandidatoStorage>();

    public ObterAcessoAoDocumentoDaInscricaoQueryHandlerTests() =>
        _storage.GerarUrlLeituraAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns("https://armazenamento.exemplo/leitura");

    [Fact(DisplayName = "Com a consulta da inscrição e a permissão da classe do documento, Erick abre o laudo sensível de Fernanda")]
    public async Task ComConsultarEAClasse_Abre()
    {
        InscricaoAdministrativaDeTeste cenario = CenarioComLaudo();
        DecisoesDeAcessoDeTeste erick = new("erick.araujo", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DocumentosSensiveisConsultar);

        Result<AcessoArquivoDoCandidatoDto> resultado = await Abrir(cenario, await Mundo(cenario), erick.Verificador, cenario.ArquivoDe("LAUDO_MEDICO"));

        resultado.Value!.Url.Should().Be(new Uri("https://armazenamento.exemplo/leitura"));
        await erick.Verificador.Received(1).ExigirAsync(
            Arg.Is<PermissionRequirement>(r => r.Permissao == CodigoDaClasse),
            Arg.Is<ResourceContext?>(r => r!.ResourceId == cenario.ArquivoDe("LAUDO_MEDICO") && r.InscricaoId == cenario.InscricaoId),
            Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Sem a consulta da inscrição, a abertura é recusada como a do documento inexistente e decide só a consulta da inscrição, que registra a negativa")]
    public async Task SemConsultarInscricoes_RecusaComoInexistente_RegistraANegativa()
    {
        InscricaoAdministrativaDeTeste cenario = CenarioComLaudo();
        DecisoesDeAcessoDeTeste kevin = new("kevin.carvalho", PermissaoSelecao.DocumentosSensiveisConsultar);

        Result<AcessoArquivoDoCandidatoDto> resultado = await Abrir(cenario, await Mundo(cenario), kevin.Verificador, cenario.ArquivoDe("LAUDO_MEDICO"));

        resultado.Error!.Code.Should().Be(CodigoDoArquivoNaoEncontrado);
        await kevin.ExigiuOAcessoAsync(cenario.InscricaoId, CodigoDeConsultarInscricoes);
        await kevin.NaoExigiuAsync(CodigoDaClasse);
        await _storage.DidNotReceiveWithAnyArgs().GerarUrlLeituraAsync(default!, default!, default, default);
    }

    [Fact(DisplayName = "Com a consulta da inscrição e sem a permissão da classe do documento, a abertura é recusada")]
    public async Task ComConsultarSemAClasse_Recusa()
    {
        InscricaoAdministrativaDeTeste cenario = CenarioComLaudo();
        DecisoesDeAcessoDeTeste kevin = new("kevin.carvalho", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DocumentosPessoaisConsultar);

        Result<AcessoArquivoDoCandidatoDto> resultado = await Abrir(cenario, await Mundo(cenario), kevin.Verificador, cenario.ArquivoDe("LAUDO_MEDICO"));

        resultado.Error!.Code.Should().Be(CodigoDoArquivoNaoEncontrado);
        await kevin.Verificador.Received(1).ExigirAsync(
            Arg.Is<PermissionRequirement>(r => r.Permissao == CodigoDaClasse), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
        await _storage.DidNotReceiveWithAnyArgs().GerarUrlLeituraAsync(default!, default!, default, default);
    }

    [Fact(DisplayName = "Integrante da banca com a permissão da classe e sem a consulta da inscrição é recusado ao abrir documento de inscrição de outro processo da unidade")]
    public async Task IntegranteSemConsultar_EmOutroProcessoDaUnidade_Recusado()
    {
        InscricaoAdministrativaDeTeste educacaoDoCampo = CenarioComLaudo(processoId: Guid.CreateVersion7());
        DecisoesDeAcessoDeTeste caroline = new("caroline.santos", PermissaoSelecao.DocumentosSensiveisConsultar);

        Result<AcessoArquivoDoCandidatoDto> resultado = await Abrir(
            educacaoDoCampo, await Mundo(educacaoDoCampo), caroline.Verificador, educacaoDoCampo.ArquivoDe("LAUDO_MEDICO"));

        resultado.Error!.Code.Should().Be(CodigoDoArquivoNaoEncontrado);
        await caroline.ExigiuOAcessoAsync(educacaoDoCampo.InscricaoId, CodigoDeConsultarInscricoes);
        await _storage.DidNotReceiveWithAnyArgs().GerarUrlLeituraAsync(default!, default!, default, default);
    }

    [Fact(DisplayName = "O arquivo que não existe é recusado sem decidir nem registrar nada")]
    public async Task ArquivoInexistente_NaoGravaDecisao()
    {
        InscricaoAdministrativaDeTeste cenario = CenarioComLaudo();
        DecisoesDeAcessoDeTeste erick = new("erick.araujo", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DocumentosSensiveisConsultar);

        Result<AcessoArquivoDoCandidatoDto> resultado = await Abrir(cenario, await Mundo(cenario), erick.Verificador, Guid.CreateVersion7());

        resultado.Error!.Code.Should().Be(CodigoDoArquivoNaoEncontrado);
        await erick.NaoExigiuNadaAsync();
        await erick.NaoRegistrouNadaAsync();
    }

    [Theory(DisplayName = "O arquivo que não está num documento da inscrição é recusado como o inexistente, sem decidir nem registrar nada")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ArquivoForaDosDocumentosDaInscricao_RecusaSemDecisao(bool retirado)
    {
        InscricaoAdministrativaDeTeste cenario = CenarioComLaudo();
        InscricaoAdministrativaDeTeste.Mundo mundo = await Mundo(cenario);
        await TirarDosDocumentosDaInscricaoAsync(cenario, mundo, retirado);
        DecisoesDeAcessoDeTeste erick = new("erick.araujo", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DocumentosSensiveisConsultar);

        Result<AcessoArquivoDoCandidatoDto> resultado = await Abrir(cenario, mundo, erick.Verificador, cenario.ArquivoDe("LAUDO_MEDICO"));

        resultado.Error!.Code.Should().Be(CodigoDoArquivoNaoEncontrado);
        await erick.NaoExigiuNadaAsync();
        await erick.NaoRegistrouNadaAsync();
        await _storage.DidNotReceiveWithAnyArgs().GerarUrlLeituraAsync(default!, default!, default, default);
    }

    [Fact(DisplayName = "O arquivo de documento da inscrição que ainda está em verificação é recusado por não estar verificado, e não como inexistente")]
    public async Task ArquivoEmVerificacaoNoDocumentoDaInscricao_RecusaPorNaoVerificado()
    {
        InscricaoAdministrativaDeTeste cenario = CenarioComLaudo();
        InscricaoAdministrativaDeTeste.Mundo mundo = await Mundo(cenario);
        ArquivoDaApresentacao arquivo = await EmVerificacaoNoMesmoDocumentoAsync(cenario, mundo);
        DecisoesDeAcessoDeTeste erick = new("erick.araujo", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DocumentosSensiveisConsultar);

        Result<AcessoArquivoDoCandidatoDto> resultado = await Abrir(cenario, mundo, erick.Verificador, arquivo.Id);

        resultado.Error!.Code.Should().Be(ArquivoDaApresentacao.NaoVerificado.Code);
        await _storage.DidNotReceiveWithAnyArgs().GerarUrlLeituraAsync(default!, default!, default, default);
    }

    [Theory(DisplayName = "O impedimento e a identidade incompleta respondem o que são, e não a recusa do documento")]
    [InlineData(ResultadoDoAcesso.Impedido, ProcessoSeletivoErrorCodes.ImpedidoPorInscricaoNoProcesso)]
    [InlineData(ResultadoDoAcesso.IdentidadeIncompleta, ProcessoSeletivoErrorCodes.IdentidadeIncompleta)]
    public async Task ImpedimentoEIdentidadeIncompleta_RespondemOQueSao(ResultadoDoAcesso desfecho, string codigo)
    {
        InscricaoAdministrativaDeTeste cenario = CenarioComLaudo();
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(desfecho);

        Result<AcessoArquivoDoCandidatoDto> resultado = await Abrir(cenario, await Mundo(cenario), verificador, cenario.ArquivoDe("LAUDO_MEDICO"));

        resultado.Error!.Code.Should().Be(codigo);
        await _storage.DidNotReceiveWithAnyArgs().GerarUrlLeituraAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task ArquivoDaCorrecao_TitularAbre()
    {
        InscricaoAdministrativaDeTeste cenario = CenarioComLaudo();
        InscricaoAdministrativaDeTeste.Mundo mundo = await Mundo(cenario);
        ArquivoDaApresentacao arquivo = ArquivoDaCorrecao(cenario, mundo);
        IUserContext titular = Substitute.For<IUserContext>();
        titular.Cpf.Returns(PersonasDeTeste.FernandaDrumond.Valor);
        titular.UserId.Returns("conta-candidato");
        Result<AcessoArquivoDoCandidatoDto> resultado = await AbrirComoTitular(cenario, mundo, arquivo, titular);
        resultado.IsSuccess.Should().BeTrue();
        await _storage.Received(1).GerarUrlLeituraAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
        await _storage.DidNotReceiveWithAnyArgs().GerarUrlDeVisualizacaoAsync(default!, default!, default!, default, default);
    }

    [Fact]
    public async Task ArquivoDaCorrecao_OperadorComPermissaoSensivelERecusadoSemDecisao()
    {
        InscricaoAdministrativaDeTeste cenario = CenarioComLaudo();
        InscricaoAdministrativaDeTeste.Mundo mundo = await Mundo(cenario);
        ArquivoDaApresentacao arquivo = ArquivoDaCorrecao(cenario, mundo);
        DecisoesDeAcessoDeTeste operador = new("operador", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DocumentosSensiveisConsultar);
        Result<AcessoArquivoDoCandidatoDto> resultado = await Abrir(cenario, mundo, operador.Verificador, arquivo.Id);
        resultado.Error!.Code.Should().Be(CodigoDoArquivoNaoEncontrado);
        await operador.NaoExigiuNadaAsync();
        await operador.NaoAvaliouNadaAsync();
        await operador.NaoRegistrouNadaAsync();
        await _storage.DidNotReceiveWithAnyArgs().GerarUrlLeituraAsync(default!, default!, default, default);
    }

    /// <summary>O arquivo é retirado do documento, ou o documento é de recurso ou de formulário de convocação e a lista da inscrição não o traz.</summary>
    private static async Task TirarDosDocumentosDaInscricaoAsync(
        InscricaoAdministrativaDeTeste cenario, InscricaoAdministrativaDeTeste.Mundo mundo, bool retirado)
    {
        if (retirado)
        {
            ApresentacaoDeDocumento documento = (await mundo.Documentos.ListarApresentacoesDaInscricaoAsync(cenario.InscricaoId)).Single();
            (await mundo.Documentos.ObterArquivoAsync(cenario.ArquivoDe("LAUDO_MEDICO")))!.Retirar(documento);
            return;
        }

        mundo.Documentos.ListarApresentacoesDaInscricaoAsync(cenario.InscricaoId, Arg.Any<CancellationToken>()).Returns([]);
    }

    private static async Task<ArquivoDaApresentacao> EmVerificacaoNoMesmoDocumentoAsync(
        InscricaoAdministrativaDeTeste cenario, InscricaoAdministrativaDeTeste.Mundo mundo)
    {
        ApresentacaoDeDocumento documento = (await mundo.Documentos.ListarApresentacoesDaInscricaoAsync(cenario.InscricaoId)).Single();
        RelogioFixo relogio = new(DateTimeOffset.UnixEpoch);
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id), cenario.InscricaoId,
            CenarioDosDocumentosDaInscricaoDeTeste.Exigencia("LAUDO"), "application/pdf", 1024, relogio, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("\"etag\"", relogio).IsSuccess.Should().BeTrue();
        mundo.Documentos.ObterArquivoAsync(arquivo.Id, Arg.Any<CancellationToken>()).Returns(arquivo);
        return arquivo;
    }

    private static ArquivoDaApresentacao ArquivoDaCorrecao(InscricaoAdministrativaDeTeste cenario, InscricaoAdministrativaDeTeste.Mundo mundo)
    {
        DocumentoExigido exigencia = CenarioDosDocumentosDaInscricaoDeTeste.Exigencia("LAUDO");
        ApresentacaoDaCorrecaoPendente apresentacao = ApresentacaoDaCorrecaoPendente.Criar(Guid.NewGuid(), exigencia, null);
        RelogioFixo relogio = new(DateTimeOffset.UnixEpoch);
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DaCorrecaoPendente(apresentacao.Id),
            cenario.InscricaoId, exigencia, "application/pdf", 1024, relogio, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("\"etag\"", relogio);
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf);
        mundo.Documentos.ObterArquivoAsync(arquivo.Id, Arg.Any<CancellationToken>()).Returns(arquivo);
        mundo.Documentos.ListarDocumentosDaCorrecaoAsync(cenario.InscricaoId, Arg.Any<CancellationToken>()).Returns([apresentacao]);
        mundo.Documentos.ListarArquivosDaInscricaoAsync(cenario.InscricaoId, Arg.Any<CancellationToken>()).Returns([arquivo]);
        return arquivo;
    }

    private Task<Result<AcessoArquivoDoCandidatoDto>> AbrirComoTitular(InscricaoAdministrativaDeTeste cenario,
        InscricaoAdministrativaDeTeste.Mundo mundo, ArquivoDaApresentacao arquivo, IUserContext titular)
    {
        IConsultasDaInscricaoDoDono consultas = Substitute.For<IConsultasDaInscricaoDoDono>();
        consultas.ExisteArquivoDoDonoAsync(arquivo.Id, cenario.ProcessoId, PersonasDeTeste.FernandaDrumond, "conta-candidato", Arg.Any<CancellationToken>()).Returns(true);
        AcessoAoDocumentoDaInscricao acesso = new(consultas, mundo.Documentos, titular,
            new PeriodoDaInscricaoResolver(mundo.Processos, mundo.Codecs, DivulgacaoDeTeste.Fuso()), DivulgacaoDeTeste.Relogio, new InscricaoDoDono(consultas, titular));
        EmissaoDoAcessoAoArquivo emissao = new(new DocumentosEnviadosDaInscricao(mundo.Documentos, Substitute.For<ICorrecaoPendenteRepository>(), new CenarioDosDocumentosDaInscricaoDeTeste().ResolverPermissao()), _storage, DivulgacaoDeTeste.Relogio);
        return ObterAcessoDoArquivoDoCandidatoQueryHandler.Handle(new(cenario.ProcessoId, arquivo.Id), acesso, emissao, titular, NullLogger.Instance, CancellationToken.None);
    }

    private static InscricaoAdministrativaDeTeste CenarioComLaudo(Guid? processoId = null) =>
        new InscricaoAdministrativaDeTeste(PersonasDeTeste.FernandaDrumond, processoId: processoId)
            .Exigencia("LAUDO_MEDICO", ClassificacaoDeProtecao.Sensivel);

    private static async Task<InscricaoAdministrativaDeTeste.Mundo> Mundo(InscricaoAdministrativaDeTeste cenario)
    {
        InscricaoAdministrativaDeTeste.Mundo mundo = cenario.Montar();
        foreach (ArquivoDaApresentacao arquivo in await mundo.Documentos.ListarArquivosDaInscricaoAsync(cenario.InscricaoId, CancellationToken.None))
        {
            mundo.Documentos.ObterArquivoAsync(arquivo.Id, Arg.Any<CancellationToken>()).Returns(arquivo);
        }

        foreach (ApresentacaoDeDocumento apresentacao in await mundo.Documentos.ListarApresentacoesDaInscricaoAsync(cenario.InscricaoId, CancellationToken.None))
        {
            mundo.Documentos.ObterApresentacaoAsync(apresentacao.Id, Arg.Any<CancellationToken>()).Returns(apresentacao);
        }

        return mundo;
    }

    private Task<Result<AcessoArquivoDoCandidatoDto>> Abrir(
        InscricaoAdministrativaDeTeste cenario, InscricaoAdministrativaDeTeste.Mundo mundo, IVerificadorDeAcesso verificador, Guid arquivoId)
    {
        ClassificacaoDaExigenciaDoArquivo classificacao = new(mundo.Documentos, new ContextoDaVersaoFixadaResolver(mundo.Processos, mundo.Codecs));
        DecisaoDoAcessoAoDocumento acesso = new(
            verificador, new PortaDePermissaoPorPar<PermissaoSelecao>(), mundo.Processos, mundo.Inscricoes, mundo.Documentos, classificacao);

        return ObterAcessoAoDocumentoDaInscricaoQueryHandler.Handle(
            new ObterAcessoAoDocumentoDaInscricaoQuery(cenario.ProcessoId, cenario.InscricaoId, arquivoId),
            acesso,
            new EmissaoDoAcessoAoArquivo(new DocumentosEnviadosDaInscricao(mundo.Documentos, NSubstitute.Substitute.For<Unifesspa.UniPlus.Selecao.Domain.Interfaces.ICorrecaoPendenteRepository>(), new CenarioDosDocumentosDaInscricaoDeTeste().ResolverPermissao()), _storage, new RelogioFixo(DateTimeOffset.UnixEpoch)),
            Substitute.For<IUserContext>(),
            NullLogger.Instance,
            CancellationToken.None);
    }
}
