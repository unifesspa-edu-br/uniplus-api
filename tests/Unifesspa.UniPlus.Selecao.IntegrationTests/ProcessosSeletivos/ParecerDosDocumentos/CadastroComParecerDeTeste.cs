namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

/// <summary>Um cadastro fictício assumido pela presidência, com o comprovante do envio e dois documentos a decidir.</summary>
internal sealed class CadastroComParecerDeTeste
{
    internal static readonly DateTimeOffset Instante = CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1);
    private static readonly Guid Etapa = Guid.CreateVersion7();
    private static readonly Guid Motivo = Guid.CreateVersion7();
    private static readonly string[] Chaves = ["arquivo_legivel", "documento_assinado"];
    private const string Familia = "FAMILIA";
    private const string Membro = "membro-1";

    private readonly DesignacaoNaBanca _quemAvalia;

    private CadastroComParecerDeTeste(
        CenarioDeDesignacaoParaAutorizacao designacoes, AvaliacaoDaConvocacao avaliacao, Guid comprovante, DesignacaoNaBanca quemAvalia)
    {
        _quemAvalia = quemAvalia;
        Designacoes = designacoes;
        Avaliacao = avaliacao;
        ComprovanteId = comprovante;
        ComprovantesLidos = [comprovante, Guid.CreateVersion7()];
    }

    internal CenarioDeDesignacaoParaAutorizacao Designacoes { get; }

    internal AvaliacaoDaConvocacao Avaliacao { get; }

    internal Guid ComprovanteId { get; }

    /// <summary>O comprovante dos documentos e o de outro envio lido, que não tem documento a decidir.</summary>
    internal IReadOnlyList<Guid> ComprovantesLidos { get; }

    internal static async Task<CadastroComParecerDeTeste> IncluirAsync(CenarioDeDesignacaoParaAutorizacao designacoes) =>
        await IncluirNaAsync(designacoes, await EncaminhamentosDeTeste.GravarUmAsync(designacoes), designacoes.Presidencia);

    /// <summary>O cadastro sobre uma avaliação já gravada, com o parecer de quem é informado, que é da banca do encaminhamento.</summary>
    internal static async Task<CadastroComParecerDeTeste> IncluirNaAsync(
        CenarioDeDesignacaoParaAutorizacao designacoes, AvaliacaoDaConvocacao avaliacao, DesignacaoNaBanca quemAvalia)
    {
        Guid comprovante = await IncluirComprovanteAsync(designacoes, avaliacao);
        designacoes.Contexto.Add(avaliacao.Assumir(quemAvalia, Instante).Value!);
        await designacoes.Contexto.SaveChangesAsync();
        return new(designacoes, avaliacao, comprovante, quemAvalia);
    }

    /// <summary>O parecer da presidência sobre a avaliação informada, ainda sem gravar.</summary>
    internal ParecerDaBanca Concluir(AvaliacaoDaConvocacao avaliacao, ParecerDaBanca? ultimoParecer)
    {
        ParecerConferido conferido = Conferir(avaliacao.Id, Chaves);
        return avaliacao.Concluir(_quemAvalia, conferido, Cifrar(conferido), ComprovantesLidos, ultimoParecer, Instante).Value!;
    }

    internal Task<ParecerDaBanca> ConcluirEGravarAsync(ParecerDaBanca? ultimoParecer = null) =>
        GravarAsync(Concluir(Avaliacao, ultimoParecer));

    /// <summary>Grava o primeiro parecer com a lista de conferência informada, com as marcações cifradas pelo cifrador.</summary>
    internal async Task<ParecerDaBanca> ConcluirComListaEGravarAsync(IReadOnlyList<string> chaves, ICifradorDoParecer cifrador)
    {
        ParecerConferido conferido = Conferir(Avaliacao.Id, chaves);
        ParecerCifrado cifrado = Cifrar(conferido);
        ConteudoCifradoDasMarcacoes marcacoes = await cifrador.CifrarAsync(
            new ConteudoDasMarcacoes(cifrado.Id, EscolhaDaListaId: null, conferido.Marcacoes), CancellationToken.None);
        return await GravarAsync(Avaliacao.Concluir(
            _quemAvalia, conferido, cifrado with { Marcacoes = marcacoes }, ComprovantesLidos, null, Instante).Value!);
    }

    /// <summary>Grava o primeiro parecer com a decisão de cada documento cifrada pelo cifrador.</summary>
    /// <param name="decisao">O conteúdo da decisão, a partir do identificador do registro dela.</param>
    /// <param name="cifrador">O cifrador do parecer.</param>
    internal async Task<ParecerDaBanca> ConcluirComDecisoesEGravarAsync(
        Func<Guid, ConteudoDoItemDoParecer> decisao, ICifradorDoParecer cifrador)
    {
        ParecerConferido conferido = Conferir(Avaliacao.Id, Chaves);
        ParecerCifrado cifrado = Cifrar(conferido);
        List<ItemCifradoDoParecer> itens = [];
        foreach (ItemCifradoDoParecer item in cifrado.Itens)
        {
            itens.Add(item with { Conteudo = await cifrador.CifrarAsync(decisao(item.Id), CancellationToken.None) });
        }

        return await GravarAsync(Avaliacao.Concluir(
            _quemAvalia, conferido, cifrado with { Itens = itens }, ComprovantesLidos, null, Instante).Value!);
    }

    /// <summary>Os serviços com a cifra local, a mesma que o ambiente de desenvolvimento usa.</summary>
    internal static ServiceProvider ServicosComCifra()
    {
        ServiceCollection servicos = new();
        servicos.AddLogging();
        servicos.AddUniPlusEncryption(configure: static opcoes =>
        {
            opcoes.Provider = "local";
            opcoes.LocalKey = Convert.ToBase64String(new byte[32]);
        });
        return servicos.BuildServiceProvider();
    }

    private async Task<ParecerDaBanca> GravarAsync(ParecerDaBanca parecer)
    {
        Designacoes.Contexto.Add(parecer);
        await Designacoes.Contexto.SaveChangesAsync();
        return parecer;
    }

    internal async Task<DevolucaoDaAvaliacao> DevolverEGravarAsync()
    {
        DevolucaoDaAvaliacao devolucao = Avaliacao.Devolver(Guid.CreateVersion7(), CenarioDeDesignacaoParaAutorizacao.Presidente,
            TextoSensivelCifrado.Reidratar([1, 2, 3]), Instante).Value!;
        Designacoes.Contexto.Add(devolucao);
        await Designacoes.Contexto.SaveChangesAsync();
        return devolucao;
    }

    private static async Task<Guid> IncluirComprovanteAsync(CenarioDeDesignacaoParaAutorizacao designacoes, AvaliacaoDaConvocacao avaliacao)
    {
        Guid inscricao = designacoes.Contexto.EncaminhamentosDaConvocacao.Local.Single(e => e.Id == avaliacao.EncaminhamentoId).InscricaoId;
        List<Guid> jaEmitidos = await ComprovantesDaAsync(designacoes, inscricao);
        if (jaEmitidos.Count > 0) { return jaEmitidos[0]; }

        await ComprovanteDeTeste.InserirAsync(designacoes.Contexto, [inscricao]);
        return (await ComprovantesDaAsync(designacoes, inscricao)).Single();
    }

    private static Task<List<Guid>> ComprovantesDaAsync(CenarioDeDesignacaoParaAutorizacao designacoes, Guid inscricao) =>
        designacoes.Contexto.Database
            .SqlQuery<Guid>($"SELECT id AS \"Value\" FROM selecao.comprovantes_inscricao WHERE inscricao_id = {inscricao}")
            .ToListAsync();

    // Um documento da própria pessoa candidata e outro de uma pessoa da família, para gravar a referência vazia e a preenchida.
    private static ParecerConferido Conferir(Guid avaliacaoId, IReadOnlyList<string> chaves)
    {
        DocumentoExigido daPessoaCandidata = Documento("exigencia_da_pessoa");
        DocumentoExigido daFamilia = Documento("exigencia_da_familia");
        ItensDaAnalise analise = ItensDaAnalise.DaEtapa(Etapa, avaliacaoId,
            [Exigencia(daPessoaCandidata, null), Exigencia(daFamilia, Membro)], Comprovacao(daPessoaCandidata, daFamilia));
        ParecerInformado informado = new(Motivo, "Os documentos atendem ao edital.",
            [.. analise.ADecidir.Select(item => new DecisaoInformada(item.ItemId, "ACEITO", null, null, null, null, null))],
            [.. chaves.Select(chave => new MarcacaoInformada(chave, "ATENDIDO"))]);
        return ParecerConferido.Conferir(informado, analise, [], [new(Motivo, SentidoDoMotivo.Favoravel)], chaves).Value!;
    }

    private static ExigenciaDoCadastro Exigencia(DocumentoExigido documento, string? ocorrencia) =>
        new(documento.Id, ocorrencia, Etapa, Obrigatoria: true, Dispensada: false, TemArquivo: true);

    private static DocumentoExigido Documento(string chave) => DocumentoExigido.Criar(ChaveLocal.Criar(chave).Value!, new DocumentoExigidoDeclarado(
        new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "RG", "Documento de identidade", "IDENTIFICACAO", ProtecaoDoDocumentoDeTeste.Pessoal),
        new MomentoDaExigencia(Guid.CreateVersion7(), Etapa, FormularioDeTeste.FormularioDaInscricao),
        new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []),
        new IndeferimentoDoDocumento(true, null, []),
        RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(true, null).Value!),
        null)).Value!;

    private static ComprovacaoDoCadastro Comprovacao(DocumentoExigido daPessoaCandidata, DocumentoExigido daFamilia)
    {
        RegraDeComprovacao[] regras =
        [
            RegraDeComprovacao.CriarRegraDeDocumento(daPessoaCandidata, 0).Value!,
            RegraDeComprovacao.CriarRegraDeDocumento(daFamilia, 1, grupoDoFormularioParaRepeticao: Familia).Value!,
        ];
        Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> enviados = new()
        {
            [daPessoaCandidata.Id] = [new ApresentacaoDocumento(Guid.CreateVersion7())],
            [daFamilia.Id] = [new ApresentacaoDocumento(Guid.CreateVersion7(), OcorrenciaId: Membro)],
        };
        return ComprovacaoDoCadastro.De(
            RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada(regras), FormularioComUmMembro(), enviados, ExigenciasQueAguardamDados.Nenhuma).Value!;
    }

    private static AvaliacaoFormulario FormularioComUmMembro()
    {
        Dictionary<string, DadoResolvido> semDados = new(StringComparer.Ordinal);
        AvaliacaoOcorrencia membro = new(Membro, [], semDados, EstadoDado.Resolvido);
        AvaliacaoGrupo familia = new(Familia, "PAGINA", Ternario.Verdadeiro, Ternario.Falso, EstadoDado.Resolvido,
            ContagemValida: true, OcorrenciaDoCandidatoValida: true, [membro]);
        return new(semDados, [], [], [familia], []);
    }

    private ParecerCifrado Cifrar(ParecerConferido conferido) => new(
        Guid.CreateVersion7(),
        ConteudoCifradoDoParecer.Reidratar([100]),
        [.. conferido.Itens.Select((decisao, indice) => new ItemCifradoDoParecer(
            Guid.CreateVersion7(), decisao.Item.ItemId, ComprovanteId, ConteudoCifradoDoParecer.Reidratar([(byte)(indice + 1)])))],
        ConteudoCifradoDasMarcacoes.Reidratar([200]));
}
