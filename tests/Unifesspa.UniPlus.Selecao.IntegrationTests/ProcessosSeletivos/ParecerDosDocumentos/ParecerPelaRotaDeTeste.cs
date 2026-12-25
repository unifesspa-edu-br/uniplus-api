namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

using Chamada = Unifesspa.UniPlus.Ingresso.Domain.Entities.Chamada;

/// <summary>Um cadastro fictício com o comprovante do envio e um documento obrigatório sem arquivo, que já cabe decidir.</summary>
internal sealed record CadastroParaParecer(Guid AvaliacaoId, Guid ConvocacaoId, Guid InscricaoId, Guid ComprovanteId, Guid ItemId);

/// <summary>A banca da etapa que analisa um documento e a pessoa que registra o parecer ou devolve o cadastro pela API.</summary>
internal sealed class ParecerPelaRotaDeTeste(
    CascadingFixture fixture, LeituraPelaRotaDeTeste leitura, Guid ofertaDeCurso, Guid exigencia) : IAsyncDisposable
{
    private const int DiasDeVigencia = 3650;
    private const string Modalidade = "AC";
    private readonly List<Guid> _motivos = [];
    private int _chamadas;

    internal LeituraPelaRotaDeTeste Leitura => leitura;
    internal DesignacaoNaBanca Designacao { get; private set; } = null!;
    internal Guid MotivoFavoravel { get; private set; }
    internal Guid MotivoDesfavoravel { get; private set; }

    private CenarioDeDesignacaoParaAutorizacao Designacoes => leitura.Cenario.Designacoes;
    private UniPlusDbContext Banco => Designacoes.Contexto;

    /// <param name="fixture">A API e o banco de teste.</param>
    /// <param name="funcao">A função, na banca, da pessoa que usa a API.</param>
    /// <param name="limite">O limite de cadastros em análise por pessoa; sem ele, a banca não limita.</param>
    /// <param name="naBancaCadastrada">Se os cadastros vão à banca que a unidade cadastra ao lado da banca do edital.</param>
    internal static async Task<ParecerPelaRotaDeTeste> CriarAsync(
        CascadingFixture fixture, FuncaoNaBanca funcao = FuncaoNaBanca.Integrante, int? limite = null, bool naBancaCadastrada = false)
    {
        (Guid OfertaDeCurso, Guid Exigencia) declarado = default;
        CenarioDeDesignacaoParaAutorizacao designacoes = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => AssuncaoPelaRotaDeTeste.CriarContexto(fixture), DiasDeVigencia,
            declararNaBancaDaEtapa: banca => banca.DeclararDistribuicaoDosCadastros(limite, "ESCOLHA_DO_AVALIADOR", "Entrevista").IsSuccess.Should().BeTrue(),
            declararNoProcesso: processo => declarado = ExigirNaEtapa(processo));
        CenarioDeCadastrosDaBanca cadastros = new(designacoes, await designacoes.BancaDaEtapaAsync());
        if (naBancaCadastrada) cadastros = await cadastros.NaBancaCadastradaAsync();
        LeituraPelaRotaDeTeste leitura = new(fixture, new AssuncaoPelaRotaDeTeste(fixture, cadastros));
        ParecerPelaRotaDeTeste parecer = new(fixture, leitura, declarado.OfertaDeCurso, declarado.Exigencia);
        await parecer.PrepararAsync(funcao);
        return parecer;
    }

    /// <param name="designacao">Com quem o cadastro fica.</param>
    /// <param name="fimDoEnvio">O fim do período de envio da convocação; sem ele, o período já terminou.</param>
    internal async Task<CadastroParaParecer> NovoCadastroAsync(DesignacaoNaBanca designacao, DateTimeOffset? fimDoEnvio = null)
    {
        (Guid chamada, Guid convocacao, Guid inscricao) = await ConvocarAsync(fimDoEnvio ?? ProcessoComHabilitacaoDeTeste.FimDoEnvio);
        AvaliacaoDaConvocacao avaliacao = await EncaminharAsync(chamada, convocacao, inscricao);
        Guid comprovante = await IncluirComprovanteAsync(Banco, convocacao, inscricao);
        Banco.Add(avaliacao.Assumir(designacao, DateTimeOffset.UtcNow).Value!);
        await Banco.SaveChangesAsync();
        return new(avaliacao.Id, convocacao, inscricao, comprovante, ItemDaAnalise.IdentificadorDe(avaliacao.Id, exigencia, null));
    }

    /// <summary>O parecer que não aceita o único documento, o mais curto que a rota aceita.</summary>
    internal object CorpoIndeferido(CadastroParaParecer cadastro, string texto, params object[] marcacoes) => new
    {
        itens = new[] { new { itemId = cadastro.ItemId, resultado = "NAO_ACEITO", motivoId = MotivoDesfavoravel, texto } },
        marcacoes,
    };

    /// <summary>O <c>ETag</c> que a consulta do cadastro devolve a quem o registra.</summary>
    internal async Task<string> ETagAsync(CadastroParaParecer cadastro)
    {
        using HttpResponseMessage consulta = await leitura.ObterAsync(LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId));
        consulta.StatusCode.Should().Be(HttpStatusCode.OK, await consulta.Content.ReadAsStringAsync());
        return consulta.Headers.ETag!.Tag;
    }

    // Para o cadastro que a pessoa não pode abrir, e que por isso não tem ETag na consulta: o teste o calcula como o servidor.
    internal async Task<string> ETagCalculadoAsync(CadastroParaParecer cadastro)
    {
        uint versao = await Banco.AvaliacoesDaConvocacao.AsNoTracking().Where(avaliacao => avaliacao.Id == cadastro.AvaliacaoId)
            .Select(avaliacao => EF.Property<uint>(avaliacao, "Version")).SingleAsync();
        return RevisaoDoCadastro.ETagDe(versao, [cadastro.ComprovanteId], null);
    }

    internal Task<HttpResponseMessage> RegistrarAsync(CadastroParaParecer cadastro, object corpo, string? etag, string? chave = null,
        WebApplicationFactory<HostAssemblyMarker>? host = null) =>
        EnviarAsync(host ?? fixture.Factory, Pedido(cadastro, "pareceres", JsonContent.Create(corpo)), etag, chave);

    /// <summary>O parecer com o corpo já escrito, enviado com o tamanho declarado no cabeçalho.</summary>
    internal Task<HttpResponseMessage> RegistrarTextoAsync(CadastroParaParecer cadastro, string json, string? etag) =>
        EnviarAsync(fixture.Factory, Pedido(cadastro, "pareceres", new StringContent(json, Encoding.UTF8, "application/json")), etag, chave: null);

    internal Task<HttpResponseMessage> DevolverAsync(CadastroParaParecer cadastro, string? justificativa, string? etag, string? chave = null) =>
        EnviarAsync(fixture.Factory, Pedido(cadastro, "devolucoes", JsonContent.Create(new { justificativa })), etag, chave);

    /// <summary>Registra o parecer que indefere o cadastro e devolve o <c>ETag</c> do cadastro concluído.</summary>
    internal async Task<string> ConcluirAsync(CadastroParaParecer cadastro, string texto = "O documento exigido não foi apresentado.")
    {
        using HttpResponseMessage resposta = await RegistrarAsync(cadastro, CorpoIndeferido(cadastro, texto), await ETagAsync(cadastro));
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return resposta.Headers.ETag!.Tag;
    }

    private static async Task<HttpResponseMessage> EnviarAsync(
        WebApplicationFactory<HostAssemblyMarker> host, HttpRequestMessage montado, string? etag, string? chave)
    {
        using HttpClient cliente = host.CreateClient();
        using HttpRequestMessage pedido = montado;
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave ?? Guid.NewGuid().ToString());
        if (etag is not null) pedido.Headers.TryAddWithoutValidation("If-Match", etag);
        return await cliente.SendAsync(pedido);
    }

    // O reenvio trava os cadastros da inscrição e grava o comprovante; o pedido, que já leu os documentos, espera por essa trava.
    internal async Task<HttpResponseMessage> DuranteUmReenvioAsync(CadastroParaParecer cadastro, Func<Task<HttpResponseMessage>> pedido)
    {
        await using MonolitoDbContext reenvio = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);
        await using IDbContextTransaction transacao = await reenvio.Database.BeginTransactionAsync();
        await TravarEEnviarAsync(reenvio, cadastro);
        Task<HttpResponseMessage> emEspera = pedido();
        await DisputaPelaRotaDeTeste.AguardarParadosAsync(fixture, PidDoBackend(reenvio), quantos: 1);
        await transacao.CommitAsync();
        return await emEspera.WaitAsync(EsperaMaxima);
    }

    /// <summary>O reenvio inteiro, do bloqueio à confirmação. Falha se tiver de esperar por alguém além do limite.</summary>
    internal async Task<CadastroParaParecer> ReenviarAsync(CadastroParaParecer cadastro)
    {
        await using MonolitoDbContext reenvio = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);
        await using IDbContextTransaction transacao = await reenvio.Database.BeginTransactionAsync();
        Guid comprovante = await TravarEEnviarAsync(reenvio, cadastro);
        await transacao.CommitAsync();
        return cadastro with { ComprovanteId = comprovante };
    }

    private async Task<Guid> TravarEEnviarAsync(MonolitoDbContext reenvio, CadastroParaParecer cadastro)
    {
        await new AvaliacoesDaConvocacaoRepository(reenvio, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = EsperaMaxima }))
            .TravarDaInscricaoParaLeituraAsync(cadastro.InscricaoId, CancellationToken.None);
        return await IncluirComprovanteAsync(reenvio, cadastro.ConvocacaoId, cadastro.InscricaoId);
    }

    internal Task<int> PareceresAsync(CadastroParaParecer cadastro) =>
        Banco.PareceresDaBanca.AsNoTracking().CountAsync(parecer => parecer.AvaliacaoId == cadastro.AvaliacaoId);

    /// <summary>Os números dos pareceres do cadastro, na ordem.</summary>
    internal Task<List<int>> NumerosDosPareceresAsync(CadastroParaParecer cadastro) =>
        Banco.PareceresDaBanca.AsNoTracking().Where(parecer => parecer.AvaliacaoId == cadastro.AvaliacaoId)
            .OrderBy(static parecer => parecer.Numero).Select(static parecer => parecer.Numero).ToListAsync();

    internal Task<List<DevolucaoDaAvaliacao>> DevolucoesAsync(CadastroParaParecer cadastro) =>
        Banco.DevolucoesDaAvaliacao.AsNoTracking().Where(devolucao => devolucao.AvaliacaoId == cadastro.AvaliacaoId).ToListAsync();

    /// <summary>Quantos cadastros em análise contam no limite da pessoa.</summary>
    internal Task<int> EmAnaliseAsync(DesignacaoNaBanca designacao) =>
        new AvaliacoesDaConvocacaoRepository(Banco, Options.Create(new TravaDoProcessoOptions()))
            .ContarDaDesignacaoAsync(designacao.Id, CancellationToken.None);

    /// <summary>Os comprovantes que o único parecer do cadastro guarda, lidos do banco.</summary>
    internal async Task<IReadOnlyList<Guid>> ComprovantesConferidosAsync(CadastroParaParecer cadastro) => (await Banco.PareceresDaBanca
        .AsNoTracking().SingleAsync(parecer => parecer.AvaliacaoId == cadastro.AvaliacaoId)).ComprovantesConferidos;

    /// <summary>Os comprovantes que cada parecer do cadastro guarda, na ordem de registro.</summary>
    internal async Task<IReadOnlyList<IReadOnlyList<Guid>>> ComprovantesPorParecerAsync(CadastroParaParecer cadastro) => [.. (await Banco
        .PareceresDaBanca.AsNoTracking().Where(parecer => parecer.AvaliacaoId == cadastro.AvaliacaoId)
        .OrderBy(static parecer => parecer.Numero).ToListAsync()).Select(static parecer => parecer.ComprovantesConferidos)];

    /// <summary>O envio do formulário da inscrição, sem resposta nem documento, e o comprovante dele.</summary>
    internal async Task<Guid> EnviarAInscricaoAsync(CadastroParaParecer cadastro)
    {
        Banco.PreenchimentosDoFormulario.Add(FormularioDaInscricaoEnviado(cadastro.InscricaoId));
        await Banco.SaveChangesAsync();
        await ComprovanteDeTeste.InserirAsync(Banco, [cadastro.InscricaoId]);
        return await Banco.ComprovantesInscricao.AsNoTracking()
            .Where(comprovante => comprovante.InscricaoId == cadastro.InscricaoId && comprovante.ConvocacaoId == null)
            .Select(static comprovante => comprovante.Id).SingleAsync();
    }

    private PreenchimentoDoFormularioRecord FormularioDaInscricaoEnviado(Guid inscricao) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao,
        FormularioCodigo = FormularioDeTeste.CodigoDaInscricao,
        FaseChave = "fase",
        VersaoConfiguracaoId = Designacoes.VersaoId,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = SituacaoDoPreenchimento.Enviado,
        EnviadoEm = CenarioDeDesignacaoParaAutorizacao.Inicio,
        CreatedAt = CenarioDeDesignacaoParaAutorizacao.Inicio,
    };

    public async ValueTask DisposeAsync()
    {
        await Banco.MotivosDeDecisaoDoProcesso.Where(motivo => _motivos.Contains(motivo.MotivoDeDecisaoOrigemId)).ExecuteDeleteAsync();
        await Banco.MotivosDeDecisao.Where(motivo => _motivos.Contains(motivo.Id)).ExecuteDeleteAsync();
        await leitura.DisposeAsync();
    }

    private HttpRequestMessage Pedido(CadastroParaParecer cadastro, string acao, HttpContent conteudo)
    {
        string rota = leitura.Rota($"{LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId)}/{acao}");
        HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(rota, UriKind.Relative));
        pedido.Content = conteudo;
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, leitura.Pessoa.Conta);
        return pedido;
    }

    private async Task PrepararAsync(FuncaoNaBanca funcao)
    {
        Designacao = await leitura.HabilitarAsync(funcao);
        MotivoFavoravel = await IncluirMotivoAsync(SentidoDoMotivo.Favoravel);
        MotivoDesfavoravel = await IncluirMotivoAsync(SentidoDoMotivo.Desfavoravel);
    }

    // O público cita a modalidade da convocação, a única que a análise conhece sem resposta de formulário.
    private static (Guid OfertaDeCurso, Guid Exigencia) ExigirNaEtapa(ProcessoSeletivo processo)
    {
        EtapaProcesso etapa = processo.Etapas.Single();
        PublicoDasEtapasDeTeste.Declarar(processo, etapa, "MODALIDADE_CONVOCACAO");
        DocumentoExigido documento = new DocumentoExigidoBuilder()
            .ComMomento(new(processo.CronogramaFases.Single().Id, etapa.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao)))
            .ComIndeferimento(new(true, null, [BaseLegal()]))
            .ComPrazoDeEmissao(new PrazoDeEmissaoBuilder().SemPrazo().Construir())
            .ComValidade(new ValidadeDoDocumentoBuilder().NaoExige().Construir())
            .Construir();
        Result definida = processo.DefinirDocumentosExigidosNosFormulariosMinimos([RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!]);
        definida.IsSuccess.Should().BeTrue(definida.Error?.Message);
        return (processo.DistribuicaoVagas.Single().OfertaCursoOrigemId, documento.Id);
    }

    private static DocumentoExigidoBaseLegal BaseLegal() => DocumentoExigidoBaseLegal.Criar(
        "Lei 12.711/2012, art. 3º", TipoAbrangencia.InternaEdital, StatusBaseLegal.Resolvido, null).Value!;

    private async Task<Guid> IncluirMotivoAsync(SentidoDoMotivo sentido)
    {
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.NotaDaEtapa.Codigo(),
            $"PARECER_{Guid.NewGuid():N}".ToUpperInvariant(), "Motivo fictício do parecer.", null, sentido)).Value!;
        Banco.Add(motivo);
        await Banco.SaveChangesAsync();
        _motivos.Add(motivo.Id);
        await EscolherNaEtapaAsync(motivo.Id);
        return motivo.Id;
    }

    private Task<int> EscolherNaEtapaAsync(Guid motivo) => Banco.Database.ExecuteSqlAsync($"""
        INSERT INTO selecao.motivos_de_decisao_do_processo
            (id, processo_seletivo_id, motivo_de_decisao_origem_id, tipo, codigo, descricao, subclassificacao, sentido,
             etapa_processo_id, versao_do_edital_de_entrada, created_at)
        SELECT {Guid.CreateVersion7()}, {Designacoes.ProcessoId}, id, tipo, codigo, descricao, subclassificacao, sentido,
            {leitura.Cenario.Banca.EtapaId!.Value}, 1, now()
        FROM selecao.motivos_de_decisao WHERE id = {motivo}
        """);

    // A consulta do cadastro lê a oferta de curso no Ingresso: a convocação precisa existir lá.
    private async Task<(Guid Chamada, Guid Convocacao, Guid Inscricao)> ConvocarAsync(DateTimeOffset fimDoEnvio)
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(Designacoes.ProcessoId, CenarioDeDesignacaoParaAutorizacao.Inicio);
        Banco.Add(inscricao);
        await Banco.SaveChangesAsync();
        Chamada chamada = ChamadaComEnvioAte(fimDoEnvio);
        IReadOnlyList<Guid> convocacoes = await ProcessoComHabilitacaoDeTeste.GravarChamadaAsync(Banco, chamada,
            () => ProcessoComHabilitacaoDeTeste.Grupo(ofertaDeCurso, Modalidade), [inscricao.Id]);
        return (chamada.Id, convocacoes[0], inscricao.Id);
    }

    private Chamada ChamadaComEnvioAte(DateTimeOffset fim) => Chamada.Criar(Designacoes.ProcessoId, ChaveLocal.Criar("fase").Value!,
        Designacoes.VersaoId, ++_chamadas, ProcessoComHabilitacaoDeTeste.InicioDoEnvio, fim,
        ProcessoComHabilitacaoDeTeste.InicioDoEnvio.AddDays(-1)).Value!;

    private async Task<AvaliacaoDaConvocacao> EncaminharAsync(Guid chamada, Guid convocacao, Guid inscricao)
    {
        AvaliacaoDaConvocacao avaliacao = EncaminhamentosDeTeste.Incluir(Designacoes, new ConvocacaoDaChamada(convocacao, inscricao, Modalidade),
            leitura.Cenario.Banca.BancaId, leitura.Cenario.PrimeiraDaAnalise, chamadaId: chamada);
        await Banco.SaveChangesAsync();
        return avaliacao;
    }

    private async Task<Guid> IncluirComprovanteAsync(UniPlusDbContext banco, Guid convocacao, Guid inscricao)
    {
        Guid comprovante = Guid.CreateVersion7();
        string modalidades = JsonSerializer.Serialize(new[] { new ModalidadeDeConcorrencia(Modalidade, "Ampla concorrência", 1) });
        await banco.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.comprovantes_inscricao
                (id, inscricao_id, numero_inscricao, instante, hash_integridade, respostas, derivados, grupos, aceites, documentos,
                 modalidades, convocacao_id, formulario_codigo, versao_configuracao_id, modalidade_codigo, modalidade_nome)
            VALUES ({comprovante}, {inscricao}, {comprovante.ToString("N")[^20..]}, now(), repeat('a', 64), jsonb_build_object(),
                jsonb_build_object(), jsonb_build_object(), jsonb_build_array(), jsonb_build_array(), {modalidades}::jsonb,
                {convocacao}, 'HABILITACAO', {Designacoes.VersaoId}, {Modalidade}, 'Ampla concorrência')
            """);
        return comprovante;
    }
}
