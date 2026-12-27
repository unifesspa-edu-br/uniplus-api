namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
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
        documento.Pessoa.Should().BeEquivalentTo(new PessoaDoDocumentoNoRecursoDto(PersonasDeTeste.NomeFernandaDrumond));
        JsonSerializer.Serialize(recurso, JsonSerializerOptions.Web).Should().NotContain(PersonasDeTeste.FernandaDrumond.Valor);
    }

    [Fact(DisplayName = "No recurso contra a classificação não vai o CPF de quem recorreu, e o ato sem cálculo responde sem curso")]
    public async Task Consulta_Classificacao_SemCpfESemCalculo()
    {
        CenarioDosDocumentosDoRecurso cenario = new();
        ComNomeSocial(cenario.Recurso);
        await ApresentarAsync(cenario.Recurso, CenarioDoRecurso.Pedido());

        ConteudoDoRecursoParaABancaDto consulta = await ConsultarAsync(cenario.Recurso);

        (consulta.Pessoa.Nome, consulta.Pessoa.Cpf).Should().Be((PersonasDeTeste.NomeSocialFernandaDrumond, null));
        consulta.ResultadoContestado!.Situacao.Codigo.Should().Be("SEM_CALCULO");
        consulta.ResultadoContestado.Cursos.Should().BeNull();
    }

    [Theory(DisplayName = "O arquivo que a decisão avaliou abre com registro; trocado o documento, nem ele nem o novo é encontrado")]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Arquivo_AvaliadoPeloResultadoContestado(bool trocou, bool pedeONovo)
    {
        (CenarioDosDocumentosDoRecurso cenario, HabilitacaoDoRecurso habilitacao) = await RecursoDaChamadaAsync();
        (CenarioDoResultadoContestado contestado, Guid avaliado, Guid? novo) = await AvaliadoAsync(cenario, habilitacao.BancaId, trocou);
        CenarioDaBancaQueJulga banca = new();
        Guid pedido = pedeONovo ? novo!.Value : avaliado;

        Result<AcessoArquivoDoCandidatoDto> aberto = await AbrirAsync(cenario, banca, pedido, contestado);

        aberto.IsSuccess.Should().Be(!trocou);
        await banca.Acesso.Received(trocou ? 0 : 1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(),
            ResourceTiposSelecao.DocumentoDaInscricao, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == pedido),
            resourceEhInscricao: false, Arg.Any<CancellationToken>());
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

    [Fact(DisplayName = "No recurso de uma chamada, vem o nome de exibição e o integrante da família sem nome")]
    public async Task Consulta_RecursoDaChamada_NomesDasPessoas()
    {
        (CenarioDosDocumentosDoRecurso cenario, _) = await RecursoDaChamadaAsync();

        IReadOnlyList<DocumentoDoRecursoParaABancaDto> documentos = (await ConsultarAsync(cenario.Recurso)).Recursos.Single().Documentos;

        PessoaDoDocumentoNoRecursoDto candidata = new(PersonasDeTeste.NomeSocialFernandaDrumond);
        documentos.Select(static documento => documento.Pessoa).Should().BeEquivalentTo(
            [candidata, candidata, candidata, new PessoaDoDocumentoNoRecursoDto("Integrante 1")],
            static opcoes => opcoes.WithStrictOrdering());
    }

    [Theory(DisplayName = "A banca da análise documental lê o nome informado do familiar, identificador ou não")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Consulta_AnaliseDocumental_MostraONomeDoFamiliar(bool identificador)
    {
        HabilitacaoDoRecurso habilitacao = new(nomeIdentificador: identificador);
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        await EnviarOsDaCandidataEDaFamiliaAsync(cenario);
        await ApresentarAsync(cenario.Recurso, CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise));

        IReadOnlyList<DocumentoDoRecursoParaABancaDto> documentos = (await ConsultarAsync(cenario.Recurso)).Recursos.Single().Documentos;

        documentos.Select(static documento => documento.Pessoa?.Nome).Should().Contain(HabilitacaoDoRecurso.NomeInventado);
    }

    [Fact(DisplayName = "No recurso contra a análise documental, vão o nome de exibição e o CPF mascarado")]
    public async Task Consulta_RecursoDaChamada_QuemRecorreu()
    {
        (CenarioDosDocumentosDoRecurso cenario, _) = await RecursoDaChamadaAsync();

        ConteudoDoRecursoParaABancaDto consulta = await ConsultarAsync(cenario.Recurso);

        consulta.Pessoa.Should().Be(new PessoaQueRecorreuDto(PersonasDeTeste.NomeSocialFernandaDrumond, PersonasDeTeste.FernandaDrumond.Mascarado));
        string json = JsonSerializer.Serialize(consulta, JsonSerializerOptions.Web);
        json.Should().NotContain(PersonasDeTeste.FernandaDrumond.Valor).And.NotContain("nomeCivil").And.NotContain("nomeSocial");
        consulta.ResultadoContestado!.Situacao.Codigo.Should().Be("SEM_ENVIO");
    }

    [Theory(DisplayName = "Quem recorreu e a pessoa dos documentos usam o nome de exibição")]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task Consulta_PreferenciaDoNome_ExibeNomeEscolhido(bool temSocial, bool prefereSocial)
    {
        (CenarioDosDocumentosDoRecurso cenario, _) = await RecursoDaChamadaAsync();
        ComPreferenciaDoNome(cenario.Recurso, temSocial, prefereSocial);
        ConteudoDoRecursoParaABancaDto consulta = await ConsultarAsync(cenario.Recurso);
        string nome = prefereSocial ? PersonasDeTeste.NomeSocialFernandaDrumond : PersonasDeTeste.NomeFernandaDrumond;

        consulta.Pessoa.Nome.Should().Be(nome);
        consulta.Recursos.Single().Documentos[0].Pessoa!.Nome.Should().Be(nome);
    }

    [Fact(DisplayName = "No recurso contra a classificação ligado a uma chamada, o nome civil de quem prefere o social não sai")]
    public async Task Consulta_ClassificacaoNaChamada_SemNomeCivil()
    {
        (CenarioDosDocumentosDoRecurso cenario, HabilitacaoDoRecurso habilitacao) = await RecursoDaChamadaAsync();
        (RecursoAbertoPelaBanca aberto, RecursosEmMemoria recursos) =
            await ClassificacaoNaChamadaAsync(cenario.Recurso, habilitacao.ChamadaId);

        ConteudoDoRecursoParaABancaDto consulta =
            (await Montagem(cenario.Recurso, recursos).MontarAsync(aberto, CancellationToken.None)).ValorEsperado();

        consulta.Pessoa.Should().Be(new PessoaQueRecorreuDto(PersonasDeTeste.NomeSocialFernandaDrumond, null));
        consulta.Recursos.Single().Documentos[0].Pessoa.Should().Be(
            new PessoaDoDocumentoNoRecursoDto(PersonasDeTeste.NomeSocialFernandaDrumond));
        JsonSerializer.Serialize(consulta, JsonSerializerOptions.Web).Should().NotContain(PersonasDeTeste.NomeFernandaDrumond);
        consulta.ResultadoContestado!.Situacao.Codigo.Should().Be("SEM_CALCULO");
    }

    [Fact(DisplayName = "No recurso contra a classificação ligado a uma chamada, o arquivo de fora do recurso não lê o cadastro")]
    public async Task Arquivo_ClassificacaoNaChamada_NaoLeOCadastro()
    {
        (CenarioDosDocumentosDoRecurso cenario, HabilitacaoDoRecurso habilitacao) = await RecursoDaChamadaAsync();
        (RecursoAbertoPelaBanca aberto, RecursosEmMemoria recursos) =
            await ClassificacaoNaChamadaAsync(cenario.Recurso, habilitacao.ChamadaId);
        CenarioDoResultadoContestado contestado = SemEnvioPublicado();
        AberturaDoArquivoDoRecursoDaBanca abertura = Abertura(cenario, new(), contestado, recursos);

        Result<AcessoArquivoDoCandidatoDto> desconhecido =
            await abertura.AbrirAsync(aberto, Guid.CreateVersion7(), FormaDeEntregaDoArquivo.ParaBaixar, CancellationToken.None);

        desconhecido.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoEncontrado);
        contestado.Resultados.ReceivedCalls().Should().BeEmpty();
        (await abertura.AbrirAsync(aberto, cenario.Documentos.Arquivos[0].Id, FormaDeEntregaDoArquivo.ParaBaixar, CancellationToken.None))
            .IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "No mesmo recurso, a banca abre o arquivo que a decisão avaliou e os que a pessoa anexou ao recorrer")]
    public async Task Arquivo_DaDecisaoEDoRecurso_AbremOsDois()
    {
        (CenarioDosDocumentosDoRecurso cenario, HabilitacaoDoRecurso habilitacao) = await RecursoDaChamadaAsync();
        (CenarioDoResultadoContestado contestado, Guid avaliado, _) = await AvaliadoAsync(cenario, habilitacao.BancaId, trocou: false);
        CenarioDaBancaQueJulga banca = new();
        Guid[] anexados = [.. cenario.Documentos.Arquivos.Select(static arquivo => arquivo.Id)];

        anexados.Should().HaveCount(4).And.NotContain(avaliado);
        foreach (Guid arquivo in anexados.Append(avaliado))
        {
            (await AbrirAsync(cenario, banca, arquivo, contestado)).IsSuccess.Should().BeTrue();
        }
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

    // O recurso contra a análise documental de uma chamada, com nome social e com os documentos da candidata e da família.
    private static async Task<(CenarioDosDocumentosDoRecurso Cenario, HabilitacaoDoRecurso Habilitacao)> RecursoDaChamadaAsync()
    {
        HabilitacaoDoRecurso habilitacao = new(comOCandidato: true);
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        ComNomeSocial(cenario.Recurso);
        await EnviarOsDaCandidataEDaFamiliaAsync(cenario);
        await ApresentarAsync(cenario.Recurso, CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise));

        return (cenario, habilitacao);
    }

    // O parecer publicado sobre um documento da mesma inscrição, com o arquivo que ele avaliou e o que a pessoa pôs no lugar depois.
    private static async Task<(CenarioDoResultadoContestado Contestado, Guid Avaliado, Guid? Novo)> AvaliadoAsync(
        CenarioDosDocumentosDoRecurso cenario, Guid banca, bool trocou)
    {
        CenarioDosDocumentosDoCadastro cadastros = new(
            deOutroCenario: (CenarioDoRecurso.ProcessoId, cenario.Recurso.Inscricao.Id, banca));
        CenarioDoResultadoContestado contestado = new(cadastros);
        RegraDeComprovacao regra = ExigenciaDaEtapaDeTeste.Exigir(cadastros.Etapa.Id, ClassificacaoDeProtecao.Pessoal);
        CadastroALer cadastro = await cadastros.ConvocarAsync(cadastros.Processo.Publicar([cadastros.Etapa], regra));
        CenarioDosDocumentosDoCadastro.Envio envio = cadastros.EnviarHabilitacao(cadastro);
        Guid arquivo = cadastros.Entregar(envio, regra).Single().Id;
        await contestado.PublicarParecerAsync(cadastro);
        Guid? novo = trocou ? cadastros.Trocar(envio, regra, preservaOAnterior: true).Id : null;

        return (contestado, arquivo, novo);
    }

    private static void ComNomeSocial(CenarioDoRecurso recurso) =>
        recurso.ComprovantesDaInscricao.ObterPorIdAsync(recurso.Inscricao.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ComprovanteDeTeste.Emitir(recurso.Inscricao, ComprovanteDeTeste.Respostas(
                ("NOME", PersonasDeTeste.NomeFernandaDrumond), ("NOME_SOCIAL", PersonasDeTeste.NomeSocialFernandaDrumond),
                ("DESEJA_NOME_SOCIAL", true), ("CPF", PersonasDeTeste.FernandaDrumond.Valor))));

    private static void ComPreferenciaDoNome(CenarioDoRecurso recurso, bool temSocial, bool prefereSocial) =>
        recurso.ComprovantesDaInscricao.ObterPorIdAsync(recurso.Inscricao.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ComprovanteDeTeste.Emitir(recurso.Inscricao, ComprovanteDeTeste.Respostas(
                ("NOME", PersonasDeTeste.NomeFernandaDrumond), ("NOME_SOCIAL", temSocial ? PersonasDeTeste.NomeSocialFernandaDrumond : null),
                ("DESEJA_NOME_SOCIAL", prefereSocial), ("CPF", PersonasDeTeste.FernandaDrumond.Valor))));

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

    // O recurso contra a classificação publicada numa chamada, com o mesmo texto e documentos do que já foi apresentado no prazo.
    private static async Task<(RecursoAbertoPelaBanca Aberto, RecursosEmMemoria Recursos)> ClassificacaoNaChamadaAsync(
        CenarioDoRecurso recurso, Guid chamada)
    {
        RecursoApresentado outro = (await recurso.Recursos.ListarDaInscricaoAsync(recurso.Inscricao.Id)).Single();
        DecisaoContestada decisao = DecisaoContestada.Criar(
            RecursoContraAClassificacaoDoPsr.DecisaoDaClassificacao.Lugar, TipoMotivoDeDecisao.Classificacao, alvo: null, chamada);
        RecursosEmMemoria recursos = new();
        await recursos.AdicionarAsync(RecursoApresentado.Criar(recurso.Prazo,
            new(recurso.Inscricao.Id, "000123", outro.ComprovanteInscricaoId), new([decisao], outro.VersaoAtual.Conteudo),
            recurso.Relogio.GetUtcNow()));

        return (await AbertoAsync(recurso, recursos), recursos);
    }

    private static async Task<RecursoAbertoPelaBanca> AbertoAsync(CenarioDoRecurso recurso, RecursosEmMemoria? recursos = null)
    {
        RecursoApresentado apresentado = (await (recursos ?? recurso.Recursos).ListarDaInscricaoAsync(recurso.Inscricao.Id)).Single();
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(
            CenarioDoRecurso.ProcessoId, recurso.Inscricao.Id, apresentado.Decisoes[0].Decisao, recurso.Relogio.GetUtcNow());
        julgamento.Receber(apresentado.Decisoes[0]);

        return new(julgamento, DecisaoDeAcessoDeTeste.Permitida(PermissaoSelecao.RecursosJulgar.Requisito));
    }

    private static RecursosReunidosNoJulgamento Reunidos(CenarioDoRecurso recurso, RecursosEmMemoria? recursos = null) =>
        new(recursos ?? recurso.Recursos, recurso.Resultados, recurso.Documentos);

    private static MontagemDoConteudoDoRecursoDaBanca Montagem(CenarioDoRecurso recurso, RecursosEmMemoria? recursos = null) => new(
        Reexames(Reunidos(recurso, recursos)), recurso.DocumentosAReenviar,
        new PessoasDosDocumentosDoRecurso(recurso.ComprovantesDaInscricao, recurso.DocumentosAReenviar, recurso.Integrantes()),
        SemEnvioPublicado().Montagem, CenarioDaClassificacaoContestada.SemCalculoPublicado(recurso.Processos));

    internal static ReexamesDoConteudoDaBanca Reexames(RecursosReunidosNoJulgamento reunidos)
    {
        ILeituraNoMesmoInstante instante = Substitute.For<ILeituraNoMesmoInstante>();
        instante.LerAsync(Arg.Any<Func<CancellationToken, Task<Result<ConteudoReunido>>>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.Arg<Func<CancellationToken, Task<Result<ConteudoReunido>>>>()(chamada.Arg<CancellationToken>()));
        IReexamesDosRecursos reexames = Substitute.For<IReexamesDosRecursos>();
        reexames.ListarDasVersoesAsync(default!, default).ReturnsForAnyArgs(new ReexamesDasVersoes([], []));
        return new(reunidos, instante, reexames, null!, null!, null!);
    }

    // O resultado contestado tem teste próprio; aqui o ato publica a falta de envio, que não abre cadastro nenhum.
    private static CenarioDoResultadoContestado SemEnvioPublicado()
    {
        CenarioDoResultadoContestado contestado = new();
        contestado.PublicarSemEnvio();

        return contestado;
    }

    private static async Task<ConteudoDoRecursoParaABancaDto> ConsultarAsync(CenarioDoRecurso recurso) =>
        (await Montagem(recurso).MontarAsync(await AbertoAsync(recurso), CancellationToken.None)).ValorEsperado();

    private static async Task<Result<AcessoArquivoDoCandidatoDto>> AbrirAsync(
        CenarioDosDocumentosDoRecurso cenario, CenarioDaBancaQueJulga banca, Guid arquivo, CenarioDoResultadoContestado? contestado = null)
    {
        return await Abertura(cenario, banca, contestado ?? SemEnvioPublicado()).AbrirAsync(
            await AbertoAsync(cenario.Recurso), arquivo, FormaDeEntregaDoArquivo.ParaBaixar, CancellationToken.None);
    }

    private static AberturaDoArquivoDoRecursoDaBanca Abertura(CenarioDosDocumentosDoRecurso cenario, CenarioDaBancaQueJulga banca,
        CenarioDoResultadoContestado contestado, RecursosEmMemoria? recursos = null) => new(
            banca.AcessoAoJulgamento, Reunidos(cenario.Recurso, recursos), cenario.Recurso.DocumentosAReenviar,
            contestado.Montagem, contestado.Cadastros.Arquivos, cenario.Emissao());
}
