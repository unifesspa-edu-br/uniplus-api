namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Grava as inscrições do cenário no processo já publicado, na versão que a publicação congelou: a enviada de Fernanda,
/// com um arquivo verificado em cada classificação e as respostas que o conjunto básico admite; o rascunho; a de Erick,
/// com o número do passaporte em claro para o repositório cifrar; a da servidora; e a que tem o grupo repetível.
/// </summary>
internal sealed class MontagemDasInscricoes(CascadingFixture fixture)
{
    private static readonly Cpf CpfDeErick = CpfDaPersona("Erick");
    private static readonly Cpf CpfDeHelena = CpfDaPersona("Helena");

    private static readonly Cpf CpfDoResponsavel = Cpf.Criar(PersonasDeTeste.Candidatas
        .First(static c => new[] { "Fernanda", "Erick", "Helena", "Kevin" }.All(n => !c.Nome.StartsWith(n, StringComparison.Ordinal))).Cpf).Value!;

    public async Task<CenarioDeAcessoAosDados> SemearAsync(ProcessoPublicado processo, bool comCin = false, bool nomesIdentificadores = false)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IServiceProvider sp = escopo.ServiceProvider;
        IInscricaoRepository inscricoes = sp.GetRequiredService<IInscricaoRepository>();
        IDocumentoDaInscricaoRepository documentos = sp.GetRequiredService<IDocumentoDaInscricaoRepository>();
        (Guid fernanda, ArquivosDaInscricao arquivos) = await AdicionarFernandaAsync(inscricoes, sp.GetRequiredService<IComprovanteDaInscricaoRepository>(), documentos, processo, sp.GetRequiredService<UniPlusDbContext>(), nomesIdentificadores);
        RascunhoDeInscricao rascunho = await AdicionarRascunhoAsync(inscricoes, documentos, processo, sp.GetRequiredService<UniPlusDbContext>());
        Guid erick = await AdicionarEnviadaAsync(inscricoes, processo, CpfDeErick, "conta-erick", comCin ? null : DadosDoCenario.PassaporteDeErick, comCin);
        Guid servidora = await AdicionarEnviadaAsync(inscricoes, processo, CpfDeHelena, PersonasDoAcesso.Caroline, null);
        Guid comGrupo = await AdicionarComGrupoAsync(inscricoes, processo);
        await sp.GetRequiredService<IUnitOfWork>().SalvarAlteracoesAsync();

        return new CenarioDeAcessoAosDados(processo, fernanda, arquivos, rascunho, erick, servidora, comGrupo);
    }

    private static Cpf CpfDaPersona(string primeiroNome) =>
        Cpf.Criar(PersonasDeTeste.Candidatas.Single(c => c.Nome.StartsWith(primeiroNome, StringComparison.Ordinal)).Cpf).Value!;

    private static async Task<(Guid Id, ArquivosDaInscricao Arquivos)> AdicionarFernandaAsync(
        IInscricaoRepository inscricoes, IComprovanteDaInscricaoRepository comprovantes, IDocumentoDaInscricaoRepository documentos, ProcessoPublicado processo, UniPlusDbContext db, bool nomesIdentificadores)
    {
        Inscricao inscricao = Inscricao.Iniciar(processo.Id, PersonasDeTeste.FernandaDrumond, "conta-fernanda", "https://idp.test", processo.VersaoId, RespostasAdmitidasDeTeste.ComFormularioDoCpf()).Value!;
        Result<ComprovanteInscricao> submissao = Submeter(inscricao, nomesIdentificadores);
        submissao.IsSuccess.Should().BeTrue(string.Join("; ", submissao.Errors.Select(e => e.Error.Message)));
        await inscricoes.AdicionarAsync(inscricao);
        await comprovantes.AdicionarComprovanteAsync(submissao.Value!);
        Guid preenchimentoId = db.PreenchimentosDoFormulario.Local.Single(p => p.InscricaoId == inscricao.Id).Id;
        return (inscricao.Id, await AdicionarArquivosAsync(documentos, inscricao.Id, preenchimentoId, processo));
    }

    private static Result<ComprovanteInscricao> Submeter(Inscricao inscricao, bool nomesIdentificadores) => inscricao.Submeter("000001",
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), RespostasDeFernanda(), SemGrupos(), []), AdmitidasDoNome(nomesIdentificadores),
            new ApuracaoDoEnvio(FormularioDeTeste.AvaliacaoSemOcultos, new Dictionary<string, JsonElement>(StringComparer.Ordinal), new Dictionary<string, DefinicaoDaResposta>(StringComparer.Ordinal), [], null), PrecondicaoIfMatch.DeTags([inscricao.ETag]), DateTimeOffset.UtcNow);

    private static async Task<ArquivosDaInscricao> AdicionarArquivosAsync(
        IDocumentoDaInscricaoRepository documentos, Guid inscricaoId, Guid preenchimentoId, ProcessoPublicado processo)
    {
        Guid pessoal = await AdicionarArquivoDoTipoAsync(documentos, inscricaoId, preenchimentoId, processo, TiposDeDocumentoDoCenario.Pessoal);
        Guid sensivel = await AdicionarArquivoDoTipoAsync(documentos, inscricaoId, preenchimentoId, processo, TiposDeDocumentoDoCenario.Sensivel);
        Guid publico = await AdicionarArquivoDoTipoAsync(documentos, inscricaoId, preenchimentoId, processo, TiposDeDocumentoDoCenario.Publico);
        Guid interno = await AdicionarArquivoDoTipoAsync(documentos, inscricaoId, preenchimentoId, processo, TiposDeDocumentoDoCenario.Interno);
        Guid identificador = await AdicionarArquivoDoTipoAsync(documentos, inscricaoId, preenchimentoId, processo, TiposDeDocumentoDoCenario.Identificador);
        Guid naoResolvido = await AdicionarArquivoVerificadoAsync(documentos, inscricaoId, preenchimentoId, ExigenciaForaDaVersao(processo.FaseId));
        return new ArquivosDaInscricao(publico, interno, pessoal, identificador, sensivel, naoResolvido);
    }

    private static async Task<RascunhoDeInscricao> AdicionarRascunhoAsync(
        IInscricaoRepository inscricoes, IDocumentoDaInscricaoRepository documentos, ProcessoPublicado processo, UniPlusDbContext db)
    {
        Inscricao rascunho = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.KevinCarvalho, processo.Id, "conta-kevin", "https://idp.test", processo.VersaoId);
        await inscricoes.AdicionarAsync(rascunho);
        Guid preenchimentoId = db.PreenchimentosDoFormulario.Local.Single(p => p.InscricaoId == rascunho.Id).Id;
        Guid arquivo = await AdicionarArquivoDoTipoAsync(documentos, rascunho.Id, preenchimentoId, processo, TiposDeDocumentoDoCenario.Pessoal);
        return new RascunhoDeInscricao(rascunho.Id, arquivo);
    }

    /// <summary>Uma inscrição enviada com CPF e, quando informado, um documento identificador para o repositório cifrar.</summary>
    private static async Task<Guid> AdicionarEnviadaAsync(
        IInscricaoRepository inscricoes, ProcessoPublicado processo, Cpf cpf, string contaId, string? passaporte, bool comCin = false)
    {
        Dictionary<string, JsonElement> respostas = RespostasDoCpf(cpf);
        Dictionary<string, DefinicaoDaResposta> definicoes = DefinicoesDoCpf();
        AcrescentarDocumento(respostas, definicoes, cpf, passaporte, comCin);
        Inscricao inscricao = Submetida(processo, cpf, contaId, "000002", respostas, definicoes, SemGrupos());
        await inscricoes.AdicionarAsync(inscricao);
        return inscricao.Id;
    }

    private static void AcrescentarDocumento(
        Dictionary<string, JsonElement> respostas, Dictionary<string, DefinicaoDaResposta> definicoes, Cpf cpf, string? passaporte, bool comCin)
    {
        if (passaporte is not null)
        {
            respostas[DadosDoCenario.Identificador] = JsonSerializer.SerializeToElement(passaporte);
            definicoes[DadosDoCenario.Identificador] = IdentificadorEmTexto();
        }

        if (comCin)
        {
            AcrescentarCin(respostas, definicoes, cpf);
        }
    }

    private static void AcrescentarCin(Dictionary<string, JsonElement> respostas, Dictionary<string, DefinicaoDaResposta> definicoes, Cpf cpf)
    {
        respostas["DOCUMENTO_IDENTIFICACAO"] = JsonSerializer.SerializeToElement("CIN");
        respostas[ConjuntoBasicoDaInscricao.CinNumero] = JsonSerializer.SerializeToElement(cpf.Valor);
        definicoes["DOCUMENTO_IDENTIFICACAO"] = new(TipoDoValorDeResposta.Opcao, Multivalorado: false, Identificador: false);
        definicoes[ConjuntoBasicoDaInscricao.CinNumero] = IdentificadorEmTexto();
    }

    /// <summary>Uma inscrição enviada com duas ocorrências do grupo repetível, cada uma com o RG do responsável.</summary>
    private static async Task<Guid> AdicionarComGrupoAsync(IInscricaoRepository inscricoes, ProcessoPublicado processo)
    {
        Dictionary<string, DefinicaoDaResposta> definicoes = DefinicoesDoCpf();
        definicoes[processo.DadoDoGrupo] = IdentificadorEmTexto();

        Inscricao inscricao = Submetida(
            processo, CpfDoResponsavel, "conta-helena", "000003", RespostasDoCpf(CpfDoResponsavel), definicoes, OcorrenciasDosResponsaveis(processo.DadoDoGrupo));
        await inscricoes.AdicionarAsync(inscricao);
        return inscricao.Id;
    }

    private static Inscricao Submetida(
        ProcessoPublicado processo, Cpf cpf, string contaId, string numero, Dictionary<string, JsonElement> respostas,
        Dictionary<string, DefinicaoDaResposta> definicoes, Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos) =>
        Inscricao.Reidratar(Guid.CreateVersion7(), processo.Id,
            TitularDaInscricao.Reidratar(cpf, contaId, TestAuthHandler.DefaultIssuer),
            EstadoDaInscricao.Reidratar(SituacaoInscricao.Enviada, numero, CancelamentoDaInscricao.Reidratar(null, null, null)),
            FormularioDaInscricao.Reidratar(processo.VersaoId, PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), respostas, grupos, []),
                new Dictionary<string, JsonElement>(StringComparer.Ordinal), definicoes, FormulariosDoProcessoDeTeste.Produtores(definicoes.Keys, grupos.Keys)), 1, new Unifesspa.UniPlus.Selecao.Domain.ValueObjects.DatasDeGravacaoDaInscricao(default, null));

    private static Dictionary<string, JsonElement> RespostasDoCpf(Cpf cpf) => new(StringComparer.Ordinal)
    {
        [ConjuntoBasicoDaInscricao.Cpf] = JsonSerializer.SerializeToElement(cpf.Valor),
    };

    private static Dictionary<string, JsonElement> RespostasDeFernanda() => new(StringComparer.Ordinal)
    {
        [ConjuntoBasicoDaInscricao.Nome] = JsonSerializer.SerializeToElement(PersonasDeTeste.NomeFernandaDrumond),
        [ConjuntoBasicoDaInscricao.DesejaNomeSocial] = JsonSerializer.SerializeToElement(true),
        [ConjuntoBasicoDaInscricao.NomeSocial] = JsonSerializer.SerializeToElement(PersonasDeTeste.NomeSocialFernandaDrumond),
    };

    private static Dictionary<string, DefinicaoDaResposta> DefinicoesDoCpf() => new(StringComparer.Ordinal)
    {
        [ConjuntoBasicoDaInscricao.Cpf] = IdentificadorEmTexto(),
    };

    private static Dictionary<string, DefinicaoDaResposta> DefinicoesDoNome(bool nomesIdentificadores)
    {
        Dictionary<string, DefinicaoDaResposta> nomes = NomesGravadosDeTeste.DefinicoesDosNomes(nomesIdentificadores);
        Dictionary<string, DefinicaoDaResposta> definicoes = DefinicoesDoCpf();
        foreach (string codigo in PreferenciaDoNome.DadosDoNome) definicoes[codigo] = nomes[codigo];
        return definicoes;
    }

    private static DefinicaoDaResposta IdentificadorEmTexto() =>
        new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: true);

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> SemGrupos() =>
        new(StringComparer.Ordinal);

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> OcorrenciasDosResponsaveis(string dadoDoGrupo) => new(StringComparer.Ordinal)
    {
        [DadosDoCenario.GrupoDeResponsaveis] =
        [
            OcorrenciaDoResponsavel("membro-1", dadoDoGrupo, DadosDoCenario.RgDoPrimeiroResponsavel),
            OcorrenciaDoResponsavel("membro-2", dadoDoGrupo, DadosDoCenario.RgDoSegundoResponsavel),
        ],
    };

    private static OcorrenciaDeGrupoInscricao OcorrenciaDoResponsavel(string identificador, string dadoDoGrupo, string rg) =>
        new(identificador, new Dictionary<string, JsonElement>(StringComparer.Ordinal) { [dadoDoGrupo] = JsonSerializer.SerializeToElement(rg) });

    private static RespostasAdmitidas AdmitidasDoNome(bool nomesIdentificadores)
    {
        Dictionary<string, DefinicaoDaResposta> definicoes = DefinicoesDoNome(nomesIdentificadores);
        return new(definicoes,
            new HashSet<string>(StringComparer.Ordinal) { ConjuntoBasicoDaInscricao.Cpf, ConjuntoBasicoDaInscricao.Nome, ConjuntoBasicoDaInscricao.DesejaNomeSocial, ConjuntoBasicoDaInscricao.NomeSocial },
            new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal), new HashSet<Guid>(),
            new Dictionary<TermoNoFormulario, TermoAdmitido>(), FormulariosDoProcessoDeTeste.Produtores(definicoes.Keys, []))
        {
            NomeCivilDoLogin = PersonasDeTeste.NomeFernandaDrumond,
            NomeSocialDoLogin = PersonasDeTeste.NomeSocialFernandaDrumond,
        };
    }

    private static DocumentoExigido ExigenciaForaDaVersao(Guid faseId) => DocumentoExigido.Criar(
        Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("exigencia_comprovante_fora_da_versao").Value!,
        new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "COMPROVANTE_FORA_DA_VERSAO", "Comprovante", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal),
            new MomentoDaExigencia(faseId, null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)),
            new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []),
            new IndeferimentoDoDocumento(false, null, []),
            RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!),
            null)).Value!;

    private static Task<Guid> AdicionarArquivoDoTipoAsync(
        IDocumentoDaInscricaoRepository documentos, Guid inscricaoId, Guid preenchimentoId, ProcessoPublicado processo, string prefixoDoTipo) =>
        AdicionarArquivoVerificadoAsync(documentos, inscricaoId, preenchimentoId, processo.ExigenciaDoTipo(prefixoDoTipo));

    private static async Task<Guid> AdicionarArquivoVerificadoAsync(
        IDocumentoDaInscricaoRepository documentos, Guid inscricaoId, Guid preenchimentoId, DocumentoExigido exigencia)
    {
        ApresentacaoDeDocumento apresentacao = ApresentacaoDeDocumento.Criar(inscricaoId, preenchimentoId, exigencia, null, null).Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DoPreenchimento(apresentacao.Id), inscricaoId, exigencia, "application/pdf", 1024, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("\"etag\"", TimeProvider.System).IsSuccess.Should().BeTrue();
        arquivo.RegistrarVerificado(1024, new string('c', 64), FormatoPermitido.Pdf).Should().BeTrue();
        await documentos.AdicionarApresentacaoAsync(apresentacao);
        await documentos.AdicionarArquivoAsync(arquivo);
        return arquivo.Id;
    }
}
