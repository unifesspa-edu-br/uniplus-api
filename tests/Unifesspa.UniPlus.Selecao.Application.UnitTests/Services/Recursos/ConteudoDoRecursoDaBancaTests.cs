namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O que a banca lê do recurso que pode abrir: a última versão, os documentos dela e o arquivo de cada um.</summary>
public sealed class ConteudoDoRecursoDaBancaTests
{
    private const string CodigoDoIdentificador = "NUMERO_DE_REGISTRO_NO_RECURSO";
    private const string SegundoTexto = "Peço também a revisão da nota de matemática usada no cálculo da classificação.";

    [Fact(DisplayName = "Mostra o texto e os documentos da última versão, com o nome de quem recorreu e sem o CPF")]
    public async Task Consulta_MostraAUltimaVersao()
    {
        CenarioDosDocumentosDoRecurso cenario = new();
        await ApresentarAsync(cenario.Recurso, CenarioDoRecurso.Pedido());
        ArquivoDaApresentacao arquivo = await cenario.Verificado();
        (await cenario.Recurso.Alterar(CenarioDoRecurso.Pedido(SegundoTexto), "\"1\"")).Errors.Should().BeEmpty();

        RecursoParaABancaDto recurso = (await ConsultarAsync(cenario.Recurso)).Recursos.Should().ContainSingle().Subject;

        recurso.Versao.Should().Be(2);
        recurso.Secoes.SelectMany(static s => s.Itens).Should().ContainSingle().Which.Valor!.Value.GetString().Should().Be(SegundoTexto);
        DocumentoDoRecursoParaABancaDto documento = recurso.Documentos.Should().ContainSingle().Subject;
        (documento.ArquivoId, documento.ExigenciaId, documento.Nome, documento.Rotulo, documento.PodeAbrir)
            .Should().Be((arquivo.Id, DocumentosNoRecursoDoPsr.Laudo, "Laudo", "Arquivo 1", true));
        documento.Pessoa.Should().BeEquivalentTo(new PessoaDoDocumentoNoRecursoDto(PersonasDeTeste.NomeFernandaDrumond, null, null));
        JsonSerializer.Serialize(recurso, JsonSerializerOptions.Web).Should().NotContain(PersonasDeTeste.FernandaDrumond.Valor);
    }

    [Fact(DisplayName = "A resposta que é identificador sai mascarada para a banca")]
    public async Task Consulta_Identificador_Mascarado()
    {
        const string numeroFicticio = "REGISTRO-FICTICIO-987654";
        CenarioDosDocumentosDoRecurso cenario = new(ajustarAColeta: PerguntaDeIdentificador);
        RecursoRequest pedido = CenarioDoRecurso.Pedido();
        Dictionary<string, JsonElement> respostas = new(pedido.Respostas!, StringComparer.Ordinal)
        {
            [CodigoDoIdentificador] = JsonSerializer.SerializeToElement(numeroFicticio),
        };
        await cenario.Verificado();
        await ApresentarAsync(cenario.Recurso, pedido with { Respostas = respostas });

        string consulta = JsonSerializer.Serialize(await ConsultarAsync(cenario.Recurso), JsonSerializerOptions.Web);

        consulta.Should().Contain(CodigoDoIdentificador).And.NotContain(numeroFicticio).And.NotContain("987654");
    }

    [Fact(DisplayName = "Quem votou e o que a banca decidiu não mudam o que a consulta do recurso mostra")]
    public async Task Consulta_NaoDependeDaVotacao()
    {
        CenarioDosDocumentosDoRecurso cenario = new();
        await cenario.Verificado();
        await ApresentarAsync(cenario.Recurso, CenarioDoRecurso.Pedido());
        RecursoAbertoPelaBanca aberto = await AbertoAsync(cenario.Recurso);
        string antes = JsonSerializer.Serialize((await Montagem(cenario.Recurso).MontarAsync(aberto, CancellationToken.None)).Value);

        JulgamentoDecididoDeTeste.Decidir(aberto.Julgamento);

        JsonSerializer.Serialize((await Montagem(cenario.Recurso).MontarAsync(aberto, CancellationToken.None)).Value).Should().Be(antes);
    }

    [Fact(DisplayName = "No recurso de uma chamada, vêm os nomes civil e social, e o integrante da família sem nome")]
    public async Task Consulta_RecursoDaChamada_NomesDasPessoas()
    {
        HabilitacaoDoRecurso habilitacao = new(comOCandidato: true);
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        ComNomeSocial(cenario.Recurso);
        await EnviarOsDaCandidataEDaFamiliaAsync(cenario);
        await ApresentarAsync(cenario.Recurso, CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise));

        IReadOnlyList<DocumentoDoRecursoParaABancaDto> documentos = (await ConsultarAsync(cenario.Recurso)).Recursos.Single().Documentos;

        PessoaDoDocumentoNoRecursoDto candidata = new(PersonasDeTeste.NomeSocialFernandaDrumond,
            PersonasDeTeste.NomeFernandaDrumond, PersonasDeTeste.NomeSocialFernandaDrumond);
        documentos.Select(static documento => documento.Pessoa).Should().BeEquivalentTo(
            [candidata, candidata, candidata, new PessoaDoDocumentoNoRecursoDto("Integrante 1", null, null)],
            static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact(DisplayName = "O arquivo da última versão abre com o rótulo, e a abertura fica registrada antes de o endereço sair")]
    public async Task Arquivo_DaUltimaVersao_RegistraEAbre()
    {
        CenarioDosDocumentosDoRecurso cenario = new();
        ArquivoDaApresentacao arquivo = await cenario.Verificado();
        await ApresentarAsync(cenario.Recurso, CenarioDoRecurso.Pedido());
        CenarioDaBancaQueJulga banca = new();

        (await AbrirAsync(cenario, banca, arquivo.Id)).IsSuccess.Should().BeTrue();

        Received.InOrder(() =>
        {
            _ = banca.Acesso.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.DocumentoDaInscricao,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == arquivo.Id), resourceEhInscricao: false, Arg.Any<CancellationToken>());
            _ = cenario.Armazenamento.GerarUrlLeituraAsync(
                arquivo.ChaveDefinitiva!, "Arquivo 1.pdf", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "O arquivo de versão anterior e o que não é do recurso não abrem nem são registrados")]
    public async Task Arquivo_ForaDaUltimaVersao_NaoAbre()
    {
        CenarioDosDocumentosDoRecurso cenario = new();
        ArquivoDaApresentacao anterior = await SubstituidoNaSegundaVersaoAsync(cenario);
        CenarioDaBancaQueJulga banca = new();

        foreach (Guid arquivo in new[] { anterior.Id, Guid.CreateVersion7() })
        {
            (await AbrirAsync(cenario, banca, arquivo)).Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoEncontrado);
        }

        banca.Acesso.ReceivedCalls().Should().BeEmpty();
        await cenario.Armazenamento.DidNotReceiveWithAnyArgs().GerarUrlLeituraAsync(default!, default!, default, default);
    }

    [Fact(DisplayName = "O arquivo ainda em verificação consta sem poder ser aberto")]
    public async Task Arquivo_EmVerificacao_NaoAbre()
    {
        CenarioDosDocumentosDoRecurso cenario = new();
        ArquivoDaApresentacao arquivo = await cenario.EmVerificacao();
        await ApresentarAsync(cenario.Recurso, CenarioDoRecurso.Pedido());
        CenarioDaBancaQueJulga banca = new();

        (await ConsultarAsync(cenario.Recurso)).Recursos.Single().Documentos.Should().ContainSingle().Which.PodeAbrir.Should().BeFalse();
        (await AbrirAsync(cenario, banca, arquivo.Id)).IsFailure.Should().BeTrue();

        banca.Acesso.ReceivedCalls().Should().BeEmpty();
    }

    private static void ComNomeSocial(CenarioDoRecurso recurso) =>
        recurso.ComprovantesDaInscricao.ObterPorIdAsync(recurso.Inscricao.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ComprovanteDeTeste.Emitir(recurso.Inscricao, ComprovanteDeTeste.Respostas(
                ("NOME", PersonasDeTeste.NomeFernandaDrumond), ("NOME_SOCIAL", PersonasDeTeste.NomeSocialFernandaDrumond),
                ("DESEJA_NOME_SOCIAL", true))));

    private static async Task EnviarOsDaCandidataEDaFamiliaAsync(CenarioDosDocumentosDoRecurso cenario)
    {
        await VerificadoAsync(cenario, DocumentosNoRecursoDoPsr.Laudo, pessoa: null);
        await VerificadoAsync(cenario, HabilitacaoDoRecurso.Identidade, pessoa: null);
        await VerificadoAsync(cenario, HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.PrimeiraPessoa);
        await VerificadoAsync(cenario, HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.SegundaPessoa);
    }

    private static ColetaDeclarada PerguntaDeIdentificador(ColetaDeclarada coleta)
    {
        DadoColetado justificativa = coleta.Campos.Single(static campo => campo.DadoCodigo == CenarioDoRecurso.Justificativa);
        FormularioProcesso formulario = coleta.Formularios.Single(static item => item.Codigo.Valor == CenarioDoRecurso.Formulario);
        DadoColetado identificador = DadoColetadoDeTeste.Coletando(CodigoDoIdentificador, 2).ComRotulo(CodigoDoIdentificador)
            .ComObrigatoriedade(Obrigatoriedade.Nunca).NaSecao(justificativa.PaginaCodigo).NoFormulario(formulario)
            .DeTexto("LIVRE").ComClassificacao("IDENTIFICADOR").Construir();

        return ColetaDeclarada.ComOpcoesDosDados(
            coleta.OpcoesDosDados, [.. coleta.Campos, identificador], coleta.GruposColetados, coleta.Formularios,
            coleta.TermosExigidos, coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados);
    }

    private static async Task<ArquivoDaApresentacao> SubstituidoNaSegundaVersaoAsync(CenarioDosDocumentosDoRecurso cenario)
    {
        ArquivoDaApresentacao anterior = await cenario.Verificado();
        await ApresentarAsync(cenario.Recurso, CenarioDoRecurso.Pedido());
        (await cenario.Retirar(anterior.Id)).IsSuccess.Should().BeTrue();
        await cenario.Verificado();
        (await cenario.Recurso.Alterar(CenarioDoRecurso.Pedido(), "\"1\"")).Errors.Should().BeEmpty();

        return anterior;
    }

    private static async Task VerificadoAsync(CenarioDosDocumentosDoRecurso cenario, Guid exigencia, string? pessoa)
    {
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> iniciado = await cenario.Iniciar(exigencia, ocorrencia: pessoa);
        iniciado.Errors.Should().BeEmpty();
        ArquivoDaApresentacao arquivo = cenario.Documentos.Arquivos.Single(item => item.Id == iniciado.Value!.ArquivoId);
        (await cenario.Confirmar(arquivo.Id)).Resposta.Errors.Should().BeEmpty();
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
    }

    private static async Task ApresentarAsync(CenarioDoRecurso recurso, RecursoRequest pedido) =>
        (await recurso.Apresentar(pedido)).Errors.Should().BeEmpty();

    private static async Task<RecursoAbertoPelaBanca> AbertoAsync(CenarioDoRecurso recurso)
    {
        RecursoApresentado apresentado = (await recurso.Recursos.ListarDaInscricaoAsync(recurso.Inscricao.Id)).Single();
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(
            CenarioDoRecurso.ProcessoId, recurso.Inscricao.Id, apresentado.Decisoes[0].Decisao, recurso.Relogio.GetUtcNow());
        julgamento.Receber(apresentado.Decisoes[0]);

        return new(julgamento, DecisaoDeAcessoDeTeste.Permitida(PermissaoSelecao.RecursosJulgar.Requisito));
    }

    private static RecursosReunidosNoJulgamento Reunidos(CenarioDoRecurso recurso) =>
        new(recurso.Recursos, recurso.Resultados, recurso.Documentos);

    private static MontagemDoConteudoDoRecursoDaBanca Montagem(CenarioDoRecurso recurso) => new(
        Reunidos(recurso), recurso.DocumentosAReenviar,
        new PessoasDosDocumentosDoRecurso(recurso.ComprovantesDaInscricao, recurso.DocumentosAReenviar, recurso.Integrantes()));

    private static async Task<ConteudoDoRecursoParaABancaDto> ConsultarAsync(CenarioDoRecurso recurso) =>
        (await Montagem(recurso).MontarAsync(await AbertoAsync(recurso), CancellationToken.None)).ValorEsperado();

    private static async Task<Result<AcessoArquivoDoCandidatoDto>> AbrirAsync(
        CenarioDosDocumentosDoRecurso cenario, CenarioDaBancaQueJulga banca, Guid arquivo)
    {
        AberturaDoArquivoDoRecursoDaBanca abertura = new(
            banca.AcessoAoJulgamento, Reunidos(cenario.Recurso), cenario.Recurso.DocumentosAReenviar, cenario.Emissao());

        return await abertura.AbrirAsync(
            await AbertoAsync(cenario.Recurso), arquivo, FormaDeEntregaDoArquivo.ParaBaixar, CancellationToken.None);
    }
}
