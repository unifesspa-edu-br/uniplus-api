namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine;

/// <summary>
/// A convocação com o laudo não aceito pela análise documental, o resultado dela publicado e o prazo de recurso já encerrado no
/// relógio real. A pessoa candidata recorre em um servidor cujo relógio ainda está dentro do prazo.
/// </summary>
internal sealed partial class ResultadoIndeferidoNaAnaliseDeTeste : IAsyncDisposable
{
    // O arquivo anexado no recurso tem o mesmo conteúdo do que a banca avaliou.
    private static readonly string ResumoDoConteudo = new('a', 64);

    private readonly CascadingFixture _fixture;
    private readonly ArquivosDoCadastroDeTeste _cadastros;
    private readonly FakeTimeProvider _dentroDoPrazo = new(DateTimeOffset.UtcNow.AddHours(-2));
    private CadastroComArquivos _cadastro = null!;
    private Guid _prazoId;
    private Guid _outraExigencia;
    private string _julgamento = string.Empty;
    private string _leitor = string.Empty;
    private bool _semBancaDeRecurso;

    private ResultadoIndeferidoNaAnaliseDeTeste(CascadingFixture fixture, ArquivosDoCadastroDeTeste cadastros) =>
        (_fixture, _cadastros) = (fixture, cadastros);

    internal Guid ArquivoAvaliado => _cadastro.Arquivos.Single().Id;

    internal Guid OutroArquivoAvaliado => _cadastros.ArquivoDoOutroDocumento!.Id;

    internal Guid InscricaoId => _cadastro.InscricaoId;

    internal Guid AvaliacaoId => _cadastro.CadastroId;

    internal Guid ProcessoId => Designacoes.ProcessoId;

    internal LeituraPelaRotaDeTeste Leitura => _cadastros.Leitura;

    internal Guid ExigenciaDoLaudo => _cadastros.ExigenciaDoLaudo;

    internal Guid OutraExigencia => _outraExigencia;

    internal string ContaDaBanca => _leitor;

    /// <summary>O motivo desfavorável usado no parecer, oferecido à etapa da banca.</summary>
    internal MotivoDeDecisao Motivo { get; private set; } = null!;

    private CenarioDeDesignacaoParaAutorizacao Designacoes => _cadastros.Leitura.Cenario.Designacoes;

    private string Recursos => $"/api/selecao/processos-seletivos/{Designacoes.ProcessoId}/inscricao/recursos";

    private IQueryable<JulgamentoDeRecurso> JulgamentosDaPessoa => Designacoes.Contexto.JulgamentosDeRecurso.AsNoTracking()
        .Where(julgamento => julgamento.InscricaoId == _cadastro.InscricaoId);

    internal static Task<ResultadoIndeferidoNaAnaliseDeTeste> CriarAsync(CascadingFixture fixture) =>
        CriarComOLaudoAsync(fixture, semBancaDeRecurso: false);

    /// <summary>A mesma situação sem forma de encaminhamento definida nem banca de recurso composta: o recurso espera a unidade indicar a banca.</summary>
    internal static Task<ResultadoIndeferidoNaAnaliseDeTeste> CriarSemBancaDeRecursoAsync(CascadingFixture fixture) =>
        CriarComOLaudoAsync(fixture, semBancaDeRecurso: true);

    private static async Task<ResultadoIndeferidoNaAnaliseDeTeste> CriarComOLaudoAsync(
        CascadingFixture fixture, bool semBancaDeRecurso, RegraDeDeliberacao? regraDosRecursos = null)
    {
        ArquivosDoCadastroDeTeste cadastros = await ArquivosDoCadastroDeTeste.CriarNaAnaliseDocumentalDaHabilitacaoAsync(
            fixture, processo => DeclararOsRecursos(processo, regraDosRecursos), regraDosRecursos);
        ResultadoIndeferidoNaAnaliseDeTeste cenario = new(fixture, cadastros) { _semBancaDeRecurso = semBancaDeRecurso };
        await cenario.IndeferirAsync();
        await cenario.PublicarAsync();
        return cenario;
    }

    internal static async Task<ResultadoIndeferidoNaAnaliseDeTeste> CriarComDoisDocumentosAsync(CascadingFixture fixture)
    {
        DocumentoExigido outro = null!;
        ArquivosDoCadastroDeTeste cadastros = await ArquivosDoCadastroDeTeste.CriarNaAnaliseDocumentalComOutroDocumentoAsync(fixture, (processo, laudo) =>
        {
            outro = ExigirOutroDocumento(processo, laudo);
            PassosDaChamadaContestadaDeTeste.DeclararORecursoDaEtapa(processo, TipoMotivoDeDecisao.AnaliseDocumental);
            return outro;
        });
        ResultadoIndeferidoNaAnaliseDeTeste cenario = new(fixture, cadastros) { _outraExigencia = outro.Id };
        await cenario.IndeferirAsync();
        await cenario.PublicarAsync();
        return cenario;
    }

    private static DocumentoExigido ExigirOutroDocumento(ProcessoSeletivo processo, DocumentoExigido laudo)
    {
        DocumentoExigido outro = DocumentoExigidoDeTeste.Novo().NaFase(processo.CronogramaFases.Single().Id)
            .NaEtapa(processo.Etapas.Single().Id).NoFormulario(PapelDoFormularioDeTeste.Habilitacao)
            .ComTipo("REGISTRO_MIGRATORIO", "Registro migratório", "IDENTIFICACAO").ComBasesLegais([DocumentoExigidoBaseLegal.Criar(
                "Lei 12.711/2012, art. 3º", TipoAbrangencia.InternaEdital, StatusBaseLegal.Resolvido, null).Value!]).Criar().Value!;
        processo.DefinirDocumentosExigidosNosFormulariosMinimos(
            [RegraDeComprovacao.CriarRegraDeDocumento(laudo, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(outro, 1).Value!])
            .IsSuccess.Should().BeTrue();
        return outro;
    }

    /// <summary>
    /// A pessoa candidata consulta o que pode contestar, anexa o laudo de novo e apresenta o recurso, tudo pelas rotas. O recurso
    /// vai à banca de recurso, já composta, e a banca que avaliou conclui o reexame do laudo anexado.
    /// </summary>
    /// <returns>O arquivo anexado no recurso.</returns>
    internal async Task<Guid> RecorrerComOLaudoAnexadoAsync()
    {
        Guid arquivo = await RecorrerAntesDoReexameAsync();
        await ConcluirOReexameAsync();
        return arquivo;
    }

    internal async Task<Guid> RecorrerAntesDoReexameAsync()
    {
        await using WebApplicationFactory<HostAssemblyMarker> servidor = _fixture.Factory.WithWebHostBuilder(
            builder => builder.ConfigureTestServices(services =>
                services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(_dentroDoPrazo))));
        using HttpClient cliente = servidor.CreateClient();
        JsonElement decisao = await DecisaoContestavelAsync(cliente);
        Guid arquivo = await AnexarAsync(cliente);
        await VerificarAsync(servidor.Services, arquivo);
        await ApresentarAsync(cliente, decisao);
        // O servidor só é encerrado depois que o julgamento abre e, havendo banca de recurso, chega a ela: é ele quem faz as duas coisas.
        await (_semBancaDeRecurso ? AguardarOJulgamentoAsync() : LocalizarNaBancaQueRecebeuAsync());
        return arquivo;
    }

    internal async Task<Guid[]> RecorrerComDoisDocumentosAsync()
    {
        Guid[] arquivos = await RecorrerComOsDoisDocumentosAsync(segundoVerificadoAntes: true);
        await ConcluirOReexameAsync();
        return arquivos;
    }

    /// <summary>A pessoa candidata recorre com os dois documentos, mas só o laudo foi verificado.</summary>
    internal Task<Guid[]> RecorrerComDoisDocumentosEmVerificacaoAsync() =>
        RecorrerComOsDoisDocumentosAsync(segundoVerificadoAntes: false);

    private async Task<Guid[]> RecorrerComOsDoisDocumentosAsync(bool segundoVerificadoAntes)
    {
        await using WebApplicationFactory<HostAssemblyMarker> servidor = _fixture.Factory.WithWebHostBuilder(
            builder => builder.ConfigureTestServices(services =>
                services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(_dentroDoPrazo))));
        using HttpClient cliente = servidor.CreateClient();
        JsonElement decisao = await DecisaoContestavelAsync(cliente);
        Guid[] arquivos = [await AnexarAsync(cliente), await AnexarAsync(cliente, _outraExigencia)];
        await VerificarAsync(servidor.Services, arquivos[0]);
        if (segundoVerificadoAntes) await VerificarAsync(servidor.Services, arquivos[1]);
        await ApresentarAsync(cliente, decisao);
        await LocalizarNaBancaQueRecebeuAsync();
        return arquivos;
    }

    /// <summary>Deixa o arquivo passar pela verificação de segurança, como o resultado que a fila entrega.</summary>
    internal Task LiberarArquivoAsync(Guid arquivo) => VerificarAsync(_fixture.Factory.Services, arquivo);

    internal async Task<Guid> RecursoIdAsync() => await Designacoes.Contexto.RecursosApresentados.AsNoTracking()
        .Where(apresentado => apresentado.InscricaoId == _cadastro.InscricaoId).Select(static apresentado => apresentado.Id).SingleAsync();

    /// <summary>A consulta, por quem integra a banca de recurso, do que há no julgamento no caminho informado.</summary>
    internal async Task<JsonElement> ConsultarComoBancaAsync(string caminho)
    {
        using HttpResponseMessage resposta = await EnviarConsultaComoBancaAsync(_fixture.Factory, caminho);
        return await CenarioDoRecursoPeloEndpoint.LerAsync(resposta, HttpStatusCode.OK);
    }

    internal async Task<HttpResponseMessage> EnviarConsultaComoBancaAsync(WebApplicationFactory<HostAssemblyMarker> servidor, string caminho)
    {
        using HttpClient cliente = servidor.CreateClient();
        using HttpRequestMessage pedido = PassosDaChamadaContestadaDeTeste.Pedido(HttpMethod.Get, $"{_julgamento}/{caminho}", _leitor);
        return await cliente.SendAsync(pedido);
    }

    internal Task<Guid> JulgamentoIdAsync() => JulgamentosDaPessoa.Select(static julgamento => julgamento.Id).SingleAsync();

    /// <summary>Os recursos sem banca da fase, como os vê quem indica a banca na unidade dela.</summary>
    internal async Task<HttpResponseMessage> ListarRecursosSemBancaAsync()
    {
        string conta = $"indicacao.{Guid.NewGuid():N}";
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
            _fixture.Factory.Services, conta, UnidadesDeTeste.Ceps.OrigemId, "selecao:bancas:indicar");
        using HttpClient cliente = _fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = PassosDaChamadaContestadaDeTeste.Pedido(HttpMethod.Get,
            $"/api/selecao/processos-seletivos/{ProcessoId}/fases/{Designacoes.Banca.FaseId}/recursos-sem-banca?include_total=true", conta);
        return await cliente.SendAsync(pedido);
    }

    public ValueTask DisposeAsync() => _cadastros.DisposeAsync();

    private async Task IndeferirAsync()
    {
        DesignacaoNaBanca avaliador = await _cadastros.Leitura.HabilitarAsync();
        _cadastro = await _cadastros.NovoAsync(avaliador, SituacaoDoArquivoDoCandidato.Verificado);
        await _cadastros.IdentificarAsync(_cadastro);
        await EntregarAInscricaoACandidataAsync();
        MotivoDeDecisao motivo = await PassosDaChamadaContestadaDeTeste.OferecerMotivoAsync(
            _cadastros, TipoMotivoDeDecisao.AnaliseDocumental);
        await PassosDaChamadaContestadaDeTeste.RegistrarParecerAsync(
            _fixture, _cadastros, _cadastro.CadastroId, ItensNaoAceitos(motivo.Id));
        Motivo = motivo;
        if (_semBancaDeRecurso) return;
        await DefinirModoAutomaticoAsync();
        await ComporBancaDeRecursoAsync();
    }

    // Sem o modo automático na análise contestada, o recurso esperaria a unidade indicar a banca.
    private async Task DefinirModoAutomaticoAsync()
    {
        Designacoes.Contexto.FormasDeEncaminhamento.Add(DefinicaoDaFormaDeEncaminhamento.Registrar(
            Designacoes.ProcessoId, _cadastros.Leitura.Cenario.Banca.BancaId, FormaEmVigor.SemDefinicao, FormaDeEncaminhamento.Automatica,
            ApoioDasFormasDeEncaminhamento.Autora, ApoioDasFormasDeEncaminhamento.Instante));
        await Designacoes.Contexto.SaveChangesAsync();
    }

    // Só a banca com presidência, vice e titular recebe o recurso.
    private async Task ComporBancaDeRecursoAsync()
    {
        VinculosDaBanca banca = await Designacoes.BancaDeRecursoAsync();
        await Designacoes.DesignarAsync(banca, new(TestAuthHandler.DefaultIssuer, $"presidencia.{Guid.NewGuid():N}"), FuncaoNaBanca.Presidencia);
        await Designacoes.DesignarAsync(banca, new(TestAuthHandler.DefaultIssuer, $"vice.{Guid.NewGuid():N}"), FuncaoNaBanca.VicePresidencia);
        _leitor = await PassosDaChamadaContestadaDeTeste.IncluirNaBancaDeRecursoAsync(_fixture, Designacoes, banca);
    }

    private object LaudoNaoAceito(Guid motivoId) => new
    {
        itemId = ItemDaAnalise.IdentificadorDe(_cadastro.CadastroId, _cadastros.ExigenciaDoLaudo, null),
        resultado = "NAO_ACEITO",
        motivoId,
        texto = "O laudo fictício não traz a assinatura.",
    };

    private object OutroNaoAceito(Guid motivoId) => new
    {
        itemId = ItemDaAnalise.IdentificadorDe(_cadastro.CadastroId, _outraExigencia, null),
        resultado = "NAO_ACEITO",
        motivoId,
        texto = "O registro fictício está ilegível.",
    };

    private object[] ItensNaoAceitos(Guid motivoId) => _outraExigencia == Guid.Empty
        ? [LaudoNaoAceito(motivoId)]
        : [LaudoNaoAceito(motivoId), OutroNaoAceito(motivoId)];

    private object[] ItensNaoAceitos(Guid motivoId, Guid[] exigencias) => exigencias.Length == 0
        ? ItensNaoAceitos(motivoId)
        : [.. exigencias.Select(exigencia => exigencia == _outraExigencia ? OutroNaoAceito(motivoId) : LaudoNaoAceito(motivoId))];

    // As rotas da pessoa candidata acham a inscrição pela conta e pelo CPF de quem chama.
    private async Task EntregarAInscricaoACandidataAsync()
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        byte[] indice = await escopo.ServiceProvider.GetRequiredService<CalculadorDoIndiceCegoDoCpf>()
            .ComputarAsync(PersonasDeTeste.FernandaDrumond.Valor);
        int alteradas = await Designacoes.Contexto.Inscricoes.Where(inscricao => inscricao.Id == _cadastro.InscricaoId)
            .ExecuteUpdateAsync(alteracao => alteracao
                .SetProperty(static inscricao => inscricao.CpfIndice, indice)
                .SetProperty(static inscricao => inscricao.ContaId, InscricaoPelaBordaDeTeste.Dono)
                .SetProperty(static inscricao => inscricao.EmissorToken, TestAuthHandler.DefaultIssuer));
        alteradas.Should().Be(1);
    }

    private async Task PublicarAsync()
    {
        Guid chamada = await Designacoes.Contexto.EncaminhamentosDaConvocacao.AsNoTracking()
            .Where(item => item.InscricaoId == _cadastro.InscricaoId).Select(static item => item.ChamadaId).SingleAsync();
        (_, IdentidadeDoItemDoEdital item) = await PassosDaChamadaContestadaDeTeste.ItemComRecursoAsync(Designacoes);
        PrazoDeRecurso prazo = await JulgamentoComRecursoNoBanco.AbrirPrazoDaChamadaAsync(
            _fixture.Factory.Services, Designacoes, (item, chamada), _dentroDoPrazo.GetUtcNow().AddHours(1));
        _prazoId = prazo.Id;
        await PassosDaChamadaContestadaDeTeste.LigarOParecerAoAtoAsync(Designacoes, _cadastro.CadastroId, prazo.AtoId);
    }

    private async Task<JsonElement> DecisaoContestavelAsync(HttpClient cliente)
    {
        JsonElement lista = await PedirAsync(cliente, HttpMethod.Get, Recursos, "recursos-da-inscricao", null, HttpStatusCode.OK);
        JsonElement prazo = lista.EnumerateArray().Should().ContainSingle().Subject;
        prazo.GetProperty("podeApresentar").GetBoolean().Should().BeTrue(prazo.GetRawText());
        return prazo.GetProperty("decisoesContestaveis").EnumerateArray().Should().ContainSingle().Subject.GetProperty("decisao");
    }

    private async Task<Guid> AnexarAsync(HttpClient cliente, Guid? exigencia = null)
    {
        const string Acesso = "acesso-arquivo-do-candidato";
        string envios = $"{Recursos}/{_prazoId}/documentos/envios";
        JsonElement inicio = await PedirAsync(cliente, HttpMethod.Post, envios, Acesso,
            new { exigenciaId = exigencia ?? _cadastros.ExigenciaDoLaudo, tipoDeMidia = "application/pdf", tamanhoBytes = 1024 },
            HttpStatusCode.Created);
        Guid arquivo = inicio.GetProperty("arquivoId").GetGuid();
        await PedirAsync(cliente, HttpMethod.Post, $"{envios}/{arquivo}/confirmacao", Acesso, new { etag = "\"etag\"" }, HttpStatusCode.OK);
        return arquivo;
    }

    private static async Task VerificarAsync(IServiceProvider servicos, Guid arquivo)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>().EndpointFor(FilasDaVerificacao.Resultados).SendAsync(
            new ResultadoDaVerificacaoDeArquivo(
                arquivo, VeredictoDaVerificacao.Verificado, MotivoDaRecusa.NaoSeAplica, ResumoDoConteudo, 1024, FormatoDoArquivo.Pdf));
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await EsperaPorCondicao.AguardarAsync(
            prazo => banco.ArquivosDaApresentacao.AsNoTracking()
                .AnyAsync(item => item.Id == arquivo && item.Situacao == SituacaoDoArquivoDoCandidato.Verificado, prazo),
            TimeSpan.FromSeconds(30),
            static () => Task.FromResult("o arquivo anexado no recurso não foi verificado"));
    }

    private Task<JsonElement> ApresentarAsync(HttpClient cliente, JsonElement decisao) => PedirAsync(
        cliente, HttpMethod.Post, $"{Recursos}/{_prazoId}", "recibo-do-recurso",
        new { decisoes = new[] { decisao }, aceites = Array.Empty<object>() }, HttpStatusCode.Created);

    // O documento anexado no recurso volta a quem avaliou antes de a banca de recurso poder abrir o julgamento.
    internal async Task ConcluirOReexameAsync(params Guid[] exigencias)
    {
        using HttpResponseMessage resposta = await EnviarConclusaoDoReexameAsync(exigencias);
        resposta.IsSuccessStatusCode.Should().BeTrue(await resposta.Content.ReadAsStringAsync());
    }

    /// <summary>Pede a conclusão dos documentos informados; sem eles, de todos os documentos por concluir.</summary>
    internal async Task<HttpResponseMessage> EnviarConclusaoDoReexameAsync(params Guid[] exigencias)
    {
        Guid recurso = await RecursoIdAsync();
        using HttpRequestMessage pedido = PassosDaChamadaContestadaDeTeste.Pedido(HttpMethod.Post,
            _cadastros.Leitura.Rota($"{ReexamePelaRotaDeTeste.Lista}/{recurso}/conclusao"), _cadastros.Leitura.Pessoa.Conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = JsonContent.Create(new { itens = ItensNaoAceitos(Motivo.Id, exigencias) });
        using HttpClient cliente = _fixture.Factory.CreateClient();
        return await cliente.SendAsync(pedido);
    }

    private async Task LocalizarNaBancaQueRecebeuAsync()
    {
        JulgamentoDeRecurso julgamento = await JulgamentoEncaminhadoAsync();
        VinculosDaBanca banca = await Designacoes.BancaDeRecursoAsync();
        julgamento.EncaminhamentoAtual!.BancaId.Should().Be(banca.BancaId);
        _julgamento = PassosDaChamadaContestadaDeTeste.RotaDoJulgamento(Designacoes.ProcessoId, banca, julgamento.Id);
    }

    private async Task AguardarOJulgamentoAsync()
    {
        IQueryable<JulgamentoDeRecurso> daPessoa = JulgamentosDaPessoa;
        await EsperaPorCondicao.AguardarAsync(
            prazo => daPessoa.AnyAsync(prazo),
            TimeSpan.FromSeconds(30),
            static () => Task.FromResult("o recurso não abriu julgamento"));
    }

    private async Task<JulgamentoDeRecurso> JulgamentoEncaminhadoAsync()
    {
        IQueryable<JulgamentoDeRecurso> daPessoa = JulgamentosDaPessoa;
        await EsperaPorCondicao.AguardarAsync(
            prazo => daPessoa.AnyAsync(static julgamento => julgamento.Encaminhamentos.Count > 0, prazo),
            TimeSpan.FromSeconds(30),
            static () => Task.FromResult("o recurso não foi encaminhado à banca"));
        return await daPessoa.Include(static julgamento => julgamento.Encaminhamentos).SingleAsync();
    }

    private static async Task<JsonElement> PedirAsync(
        HttpClient cliente, HttpMethod metodo, string rota, string recurso, object? corpo, HttpStatusCode esperado)
    {
        using HttpResponseMessage resposta = await InscricaoPelaBordaDeTeste.EnviarAsync(cliente, metodo, rota, recurso, corpo, null, null);
        return await CenarioDoRecursoPeloEndpoint.LerAsync(resposta, esperado);
    }
}
