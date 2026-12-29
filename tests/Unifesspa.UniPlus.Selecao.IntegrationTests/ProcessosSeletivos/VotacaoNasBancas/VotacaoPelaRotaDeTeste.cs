namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.VotacaoNasBancas;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

/// <summary>Um cadastro fictício já enviado à banca que decide por votação.</summary>
internal sealed record CadastroEmVotacao(Guid AvaliacaoId, Guid ConvocacaoId, Guid InscricaoId);

/// <summary>A banca de três titulares que decide por votação, cada um com a própria conta e as permissões da análise.</summary>
internal sealed class VotacaoPelaRotaDeTeste(CascadingFixture fixture, CenarioDeCadastrosDaBanca cadastros) : IAsyncDisposable
{
    internal const string Observacao = "O documento está ilegível.";
    internal const string Fundamentacao = "O documento não comprova o requisito.";
    private const string Modalidade = "AC";
    private static readonly string Modalidades =
        JsonSerializer.Serialize(new[] { new ModalidadeDeConcorrencia(Modalidade, "Ampla concorrência", 1) });

    internal LeituraPelaRotaDeTeste Integrante { get; private set; } = null!;
    internal LeituraPelaRotaDeTeste Presidencia { get; private set; } = null!;
    internal LeituraPelaRotaDeTeste Vice { get; private set; } = null!;
    internal Guid MotivoDesfavoravel { get; private set; }

    /// <summary>A banca do edital ao lado da qual a unidade cadastrou a da votação; só se preenche na votação em banca cadastrada.</summary>
    internal CenarioDeCadastrosDaBanca BancaDoEdital { get; private set; } = null!;

    private UniPlusDbContext Banco => cadastros.Designacoes.Contexto;

    internal static async Task<VotacaoPelaRotaDeTeste> CriarAsync(CascadingFixture fixture, RegraDeDeliberacao? regra = null) =>
        await ComTitularesAsync(fixture, await NovosCadastrosAsync(fixture, regra));

    /// <summary>A mesma banca de três titulares, mas cadastrada pela unidade: ninguém dela é designado à banca do edital.</summary>
    internal static async Task<VotacaoPelaRotaDeTeste> CriarNaBancaCadastradaAsync(CascadingFixture fixture)
    {
        CenarioDeCadastrosDaBanca doEdital = await NovosCadastrosAsync(fixture, regra: null);
        VotacaoPelaRotaDeTeste votacao = await ComTitularesAsync(fixture, await doEdital.NaBancaCadastradaAsync());
        votacao.BancaDoEdital = doEdital;
        return votacao;
    }

    private static Task<CenarioDeCadastrosDaBanca> NovosCadastrosAsync(CascadingFixture fixture, RegraDeDeliberacao? regra) =>
        CenarioDeCadastrosDaBanca.CriarComVotacaoAsync(() => AssuncaoPelaRotaDeTeste.CriarContexto(fixture), regra);

    private static async Task<VotacaoPelaRotaDeTeste> ComTitularesAsync(CascadingFixture fixture, CenarioDeCadastrosDaBanca cadastros)
    {
        VotacaoPelaRotaDeTeste votacao = new(fixture, cadastros);
        votacao.Integrante = await votacao.TitularAsync(FuncaoNaBanca.Integrante);
        votacao.Presidencia = await votacao.TitularAsync(FuncaoNaBanca.Presidencia);
        votacao.Vice = await votacao.TitularAsync(FuncaoNaBanca.VicePresidencia);
        votacao.MotivoDesfavoravel = await votacao.IncluirMotivoAsync();
        return votacao;
    }

    internal async Task<CadastroEmVotacao> NovoCadastroAsync()
    {
        Guid avaliacaoId = await cadastros.NovoCadastroConvocadoAsync();
        EncaminhamentoDaConvocacao encaminhamento = await EncaminhamentoAsync(avaliacaoId);
        await IncluirComprovanteAsync(encaminhamento);
        return new(avaliacaoId, encaminhamento.ConvocacaoId, encaminhamento.InscricaoId);
    }

    /// <summary>O <c>ETag</c> que a consulta do cadastro devolve.</summary>
    internal static async Task<string> ETagAsync(LeituraPelaRotaDeTeste quem, CadastroEmVotacao cadastro)
    {
        using HttpResponseMessage consulta = await quem.ObterAsync(LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId));
        consulta.StatusCode.Should().Be(HttpStatusCode.OK, await consulta.Content.ReadAsStringAsync());
        return consulta.Headers.ETag!.Tag;
    }

    internal Task<HttpResponseMessage> VotarAsync(LeituraPelaRotaDeTeste quem, CadastroEmVotacao cadastro, string? etag,
        string sentido = "DESFAVORAVEL", string? chave = null, string observacao = Observacao, int numero = 1) => EnviarAsync(quem, cadastro,
            "votos", new { numeroDaVotacao = numero, sentido, marcacoes = Array.Empty<object>(), observacao }, etag, chave);

    internal async Task VotarComSucessoAsync(LeituraPelaRotaDeTeste quem, CadastroEmVotacao cadastro, int numero = 1)
    {
        using HttpResponseMessage resposta = await VotarAsync(quem, cadastro, await ETagAsync(quem, cadastro), numero: numero);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    internal Task<HttpResponseMessage> EncerrarAsync(
        LeituraPelaRotaDeTeste quem, CadastroEmVotacao cadastro, int numero = 1, string? chave = null) =>
        EnviarAsync(quem, cadastro, "encerramentos", new { numeroDaVotacao = numero }, etag: null, chave);

    /// <summary>A integrante e a presidência votam, e a presidência encerra a votação.</summary>
    internal async Task DecidirAsync(CadastroEmVotacao cadastro, int numero = 1)
    {
        await VotarComSucessoAsync(Integrante, cadastro, numero);
        await VotarComSucessoAsync(Presidencia, cadastro, numero);
        using HttpResponseMessage encerramento = await EncerrarAsync(Presidencia, cadastro, numero);
        encerramento.StatusCode.Should().Be(HttpStatusCode.Created, await encerramento.Content.ReadAsStringAsync());
    }

    internal Task<HttpResponseMessage> RegistrarParecerAsync(
        LeituraPelaRotaDeTeste quem, CadastroEmVotacao cadastro, string? etag, int numero = 1, string? chave = null) =>
        EnviarAsync(quem, cadastro, "pareceres-da-votacao",
            new { numeroDaVotacao = numero, motivoId = MotivoDesfavoravel, fundamentacao = Fundamentacao },
            etag, chave);

    internal Task<HttpResponseMessage> DevolverAsync(LeituraPelaRotaDeTeste quem, CadastroEmVotacao cadastro, string? etag) =>
        EnviarAsync(quem, cadastro, "devolucoes", new { justificativa = "O documento precisa de outra conferência." }, etag, chave: null);

    internal static Task<JsonElement> ConsultarAsync(LeituraPelaRotaDeTeste quem, CadastroEmVotacao cadastro) =>
        quem.CorpoAsync($"{LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId)}/votacao", "votacao-da-avaliacao");

    internal async Task<HttpResponseMessage> EnviarAsync(LeituraPelaRotaDeTeste quem, CadastroEmVotacao cadastro, string acao,
        object corpo, string? etag, string? chave)
    {
        string rota = quem.Rota($"{LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId)}/{acao}");
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(rota, UriKind.Relative));
        pedido.Content = JsonContent.Create(corpo);
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, quem.Pessoa.Conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave ?? Guid.NewGuid().ToString());
        if (etag is not null) pedido.Headers.TryAddWithoutValidation("If-Match", etag);
        return await cliente.SendAsync(pedido);
    }

    internal Task<int> VotosAsync(CadastroEmVotacao cadastro) =>
        Banco.VotosDaAvaliacao.AsNoTracking().CountAsync(voto => voto.AvaliacaoId == cadastro.AvaliacaoId);

    /// <summary>Se o banco ainda conta algum voto sobre o cadastro.</summary>
    internal Task<bool> HaVotoVigenteAsync(CadastroEmVotacao cadastro) =>
        VotosVigentes.Todos(Banco).AnyAsync(voto => voto.AvaliacaoId == cadastro.AvaliacaoId);

    /// <summary>Põe o cadastro em uma sessão da banca com falta registrada, direto no banco: a banca que vota não declara sessão.</summary>
    internal async Task RegistrarFaltaNoBancoAsync(CadastroEmVotacao cadastro)
    {
        Guid sessaoId = Guid.CreateVersion7();
        await InserirSessaoAsync(sessaoId, await EncaminhamentoAsync(cadastro.AvaliacaoId));
        ParticipanteDaSessao participacao = ParticipanteDaSessao.Incluir(
            sessaoId, cadastro.AvaliacaoId, null, new PessoaDaBanca("emissor", "quem-agenda"), DateTimeOffset.UtcNow);
        Banco.Add(participacao);
        await Banco.SaveChangesAsync();
        await InserirFaltaAsync(participacao.Id);
    }

    private Task<int> InserirSessaoAsync(Guid sessaoId, EncaminhamentoDaConvocacao encaminhamento) => Banco.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.sessoes_da_banca
                (id, processo_seletivo_id, banca_id, chamada_id, versao_configuracao_id, forma, inicia_em, termina_em, local,
                 versao_da_sessao, numero_do_aviso, numero_da_ultima_alteracao, agendada_por_emissor, agendada_por_conta_id,
                 agendada_em, created_at)
            VALUES ({sessaoId}, {cadastros.ProcessoId}, {encaminhamento.BancaId}, {encaminhamento.ChamadaId},
                {encaminhamento.VersaoConfiguracaoId}, 'PRESENCIAL', now() - interval '1 hour', now(), 'Sala 3 do prédio de teste',
                1, 1, 0, 'emissor', 'quem-agenda', now(), now())
            """);

    private async Task InserirFaltaAsync(Guid participacaoId)
    {
        PresencaNaSessao falta = PresencaNaSessao.Registrar(
            new PresencaConferida(participacaoId, 1, SituacaoDaPresenca.Falta, MotivoDesfavoravel, false),
            0, null, new PessoaDaBanca("emissor", "quem-registra"), DateTimeOffset.UtcNow);
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        AgendaDasBancasRepository agenda = new(Banco, servicos.GetRequiredService<IOptions<TravaDoProcessoOptions>>(),
            servicos.GetRequiredService<IUniPlusEncryptionService>(), servicos.GetRequiredService<IUniPlusBlindIndexService>());
        await agenda.AdicionarPresencasAsync([falta], CancellationToken.None);
        await Banco.SaveChangesAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await Banco.MotivosDeDecisaoDoProcesso.Where(motivo => motivo.MotivoDeDecisaoOrigemId == MotivoDesfavoravel).ExecuteDeleteAsync();
        await Banco.MotivosDeDecisao.Where(motivo => motivo.Id == MotivoDesfavoravel).ExecuteDeleteAsync();
        await cadastros.DisposeAsync();
    }

    private async Task<EncaminhamentoDaConvocacao> EncaminhamentoAsync(Guid avaliacaoId)
    {
        Guid encaminhamentoId = (await cadastros.CadastroAsync(avaliacaoId)).EncaminhamentoId;
        return await Banco.EncaminhamentosDaConvocacao.AsNoTracking().SingleAsync(item => item.Id == encaminhamentoId);
    }

    private async Task<LeituraPelaRotaDeTeste> TitularAsync(FuncaoNaBanca funcao)
    {
        LeituraPelaRotaDeTeste titular = new(fixture, new AssuncaoPelaRotaDeTeste(fixture, cadastros));
        await titular.HabilitarAsync(funcao);
        return titular;
    }

    private async Task<Guid> IncluirMotivoAsync()
    {
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.NotaDaEtapa.Codigo(),
            $"VOTACAO_{Guid.NewGuid():N}".ToUpperInvariant(), "Motivo fictício do parecer.", null, SentidoDoMotivo.Desfavoravel)).Value!;
        Banco.Add(motivo);
        await Banco.SaveChangesAsync();
        await EscolherNaEtapaAsync(motivo.Id);
        return motivo.Id;
    }

    private Task<int> EscolherNaEtapaAsync(Guid motivo) => Banco.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.motivos_de_decisao_do_processo
                (id, processo_seletivo_id, motivo_de_decisao_origem_id, tipo, codigo, descricao, subclassificacao, sentido,
                 etapa_processo_id, versao_do_edital_de_entrada, created_at)
            SELECT {Guid.CreateVersion7()}, {cadastros.ProcessoId}, id, tipo, codigo, descricao, subclassificacao, sentido,
                {cadastros.Banca.EtapaId!.Value}, 1, now()
            FROM selecao.motivos_de_decisao WHERE id = {motivo}
            """);

    private Task<int> IncluirComprovanteAsync(EncaminhamentoDaConvocacao encaminhamento)
    {
        Guid comprovante = Guid.CreateVersion7();
        return Banco.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.comprovantes_inscricao
                (id, inscricao_id, numero_inscricao, instante, hash_integridade, respostas, derivados, grupos, aceites, documentos,
                 modalidades, convocacao_id, formulario_codigo, versao_configuracao_id, modalidade_codigo, modalidade_nome)
            VALUES ({comprovante}, {encaminhamento.InscricaoId}, {comprovante.ToString("N")[^20..]}, now(), repeat('a', 64),
                jsonb_build_object(), jsonb_build_object(), jsonb_build_object(), jsonb_build_array(), jsonb_build_array(),
                {Modalidades}::jsonb, {encaminhamento.ConvocacaoId}, 'HABILITACAO', {encaminhamento.VersaoConfiguracaoId},
                {Modalidade}, 'Ampla concorrência')
            """);
    }
}
