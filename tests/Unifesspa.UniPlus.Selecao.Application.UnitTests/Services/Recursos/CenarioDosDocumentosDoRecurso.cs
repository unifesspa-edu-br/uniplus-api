namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Os quatro pedidos sobre os documentos do recurso, com o prazo e a inscrição de <see cref="CenarioDoRecurso"/>.</summary>
internal sealed class CenarioDosDocumentosDoRecurso
{
    internal const string ETag = "\"etag\"";

    private readonly IArquivoDoCandidatoStorage _armazenamento = Substitute.For<IArquivoDoCandidatoStorage>();

    public CenarioDosDocumentosDoRecurso(
        bool enviada = true, HabilitacaoDoRecurso? habilitacao = null, Func<ColetaDeclarada, ColetaDeclarada>? ajustarAColeta = null)
    {
        Recurso = new(enviada, habilitacao: habilitacao, ajustarAColeta: ajustarAColeta);
        _armazenamento.GerarUrlUploadAsync(default!, default!, default, default).ReturnsForAnyArgs("https://armazenamento.exemplo/envio");
        _armazenamento.GerarUrlLeituraAsync(default!, default!, default, default).ReturnsForAnyArgs("https://armazenamento.exemplo/leitura");
    }

    internal CenarioDoRecurso Recurso { get; }

    internal DocumentosDoRecursoEmMemoria Documentos => Recurso.Documentos;

    internal IArquivoDoCandidatoStorage Armazenamento => _armazenamento;

    internal IArquivosAApagarRepository ArquivosAApagar { get; } = Substitute.For<IArquivosAApagarRepository>();

    internal Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> Iniciar(
        Guid? exigencia, string? tipo = "application/pdf", long? tamanho = 1024, Guid? prazo = null, string? ocorrencia = null) =>
        IniciarEnvioDeDocumentoDoRecursoCommandHandler.Handle(
            new(CenarioDoRecurso.ProcessoId, prazo ?? Recurso.Prazo.Id, exigencia, tipo, tamanho, ocorrencia), Recurso.Processos,
            new(Recurso.Consulta, Recurso.Direito, Documentos, Documentos.Repositorio, _armazenamento, Recurso.DocumentosAReenviar, Recurso.Relogio),
            Recurso.UnidadeDeTrabalho, CancellationToken.None);

    internal Task<(Result<ArquivoDaApresentacaoDto> Resposta, IEnumerable<object> Mensagens)> Confirmar(Guid arquivo, string etag = ETag) =>
        ConfirmarEnvioDeDocumentoDoRecursoCommandHandler.Handle(
            new(CenarioDoRecurso.ProcessoId, Recurso.Prazo.Id, arquivo, etag), Recurso.Processos,
            new(Leitura(), Documentos.Repositorio, Options.Create(new ReconciliacaoDaVerificacaoOptions()), Recurso.Relogio),
            Recurso.UnidadeDeTrabalho, CancellationToken.None);

    internal Task<Result> Retirar(Guid arquivo) => RetirarArquivoDoRecursoCommandHandler.Handle(
        new(CenarioDoRecurso.ProcessoId, Recurso.Prazo.Id, arquivo), Recurso.Processos,
        new(Leitura(), Documentos, Documentos.Repositorio, ArquivosAApagar, Recurso.Relogio), Recurso.UnidadeDeTrabalho, CancellationToken.None);

    internal Task<Result<AcessoArquivoDoCandidatoDto>> Abrir(Guid arquivo) => ObterAcessoAoArquivoDoRecursoQueryHandler.Handle(
        new(CenarioDoRecurso.ProcessoId, Recurso.Prazo.Id, arquivo), Leitura(), Emissao(),
        Recurso.DocumentosAReenviar, Recurso.Usuario, NullLogger.Instance, CancellationToken.None);

    // O acesso do recurso não lê os documentos da inscrição; o serviço os recebe para as outras aberturas.
    internal EmissaoDoAcessoAoArquivo Emissao() => new(
        new DocumentosEnviadosDaInscricao(Substitute.For<IDocumentoDaInscricaoRepository>(), Substitute.For<ICorrecaoPendenteRepository>(),
            new CenarioDosDocumentosDaInscricaoDeTeste().ResolverPermissao()),
        _armazenamento, Recurso.Relogio);

    internal async Task<ArquivoDaApresentacao> Pendente(Guid? exigencia = null)
    {
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> iniciado = await Iniciar(exigencia ?? DocumentosNoRecursoDoPsr.Laudo);
        iniciado.Errors.Should().BeEmpty();

        return Documentos.Arquivos.Single(arquivo => arquivo.Id == iniciado.Value!.ArquivoId);
    }

    internal async Task<ArquivoDaApresentacao> EmVerificacao(bool consta = false)
    {
        ArquivoDaApresentacao arquivo = await Pendente();
        (await Confirmar(arquivo.Id)).Resposta.Errors.Should().BeEmpty();
        if (consta)
        {
            arquivo.ApresentarNoRecurso(Recurso.Relogio.GetUtcNow());
        }

        return arquivo;
    }

    internal async Task<ArquivoDaApresentacao> Verificado(bool consta = false)
    {
        ArquivoDaApresentacao arquivo = await EmVerificacao(consta);
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();

        return arquivo;
    }

    internal async Task<ArquivoDaApresentacao> Recusado(bool consta = false)
    {
        ArquivoDaApresentacao arquivo = await EmVerificacao(consta);
        arquivo.RegistrarRecusa(MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca).Should().BeTrue();

        return arquivo;
    }

    private LeituraDoArquivoDoRecurso Leitura() => new(Recurso.Consulta, Documentos);
}
