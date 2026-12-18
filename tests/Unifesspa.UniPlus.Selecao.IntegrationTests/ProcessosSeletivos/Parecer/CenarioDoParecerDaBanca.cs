namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.Parecer;

using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class CenarioDoParecerDaBanca(
    CascadingFixture fixture, CenarioDeDesignacaoParaAutorizacao designacoes, string conta) : IAsyncDisposable
{
    internal Guid ProcessoId => designacoes.ProcessoId;
    internal Guid FaseId => designacoes.Banca.FaseId;
    internal Guid BancaId => designacoes.Banca.BancaId;
    internal string Conta => conta;
    internal Guid MotivoDesfavoravelId { get; private set; }
    internal Guid MotivoFavoravelId { get; private set; }
    internal Guid MotivoNaoEscolhidoId { get; private set; }

    internal static async Task<CenarioDoParecerDaBanca> CriarAsync(CascadingFixture fixture, Func<Unifesspa.UniPlus.Infrastructure.Core.Persistence.UniPlusDbContext> criarContexto)
    {
        CenarioDeDesignacaoParaAutorizacao designacoes = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(criarContexto, 3650);
        string conta = Guid.NewGuid().ToString();
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
        await designacoes.DesignarAsync(designacoes.Banca, new PessoaDaBanca(TestAuthHandler.DefaultIssuer, conta), FuncaoNaBanca.Integrante);
        CenarioDoParecerDaBanca cenario = new(fixture, designacoes, conta);
        await cenario.SemearMotivosAsync();
        return cenario;
    }

    private async Task SemearMotivosAsync()
    {
        MotivoDesfavoravelId = await SemearMotivoAsync(SentidoDoMotivo.Desfavoravel);
        MotivoFavoravelId = await SemearMotivoAsync(SentidoDoMotivo.Favoravel);
        MotivoNaoEscolhidoId = await SemearMotivoAsync(SentidoDoMotivo.Desfavoravel, escolher: false);
    }

    private async Task<Guid> SemearMotivoAsync(SentidoDoMotivo sentido, bool escolher = true)
    {
        Result<MotivoDeDecisao> resultado = MotivoDeDecisao.Criar(new CamposDoMotivo(
            Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato.CodigoDeContratoExtensions.Codigo(TipoMotivoDeDecisao.HomologacaoDasInscricoes), $"PARECER_{Guid.NewGuid():N}".ToUpperInvariant(),
            "Condições da inscrição conferidas pela banca", null, sentido));
        MotivoDeDecisao motivo = resultado.Value ?? throw new InvalidOperationException(
            $"Motivo inválido: {string.Join(", ", resultado.Errors.Select(e => e.Error.Code))}");
        designacoes.Contexto.MotivosDeDecisao.Add(motivo);
        await designacoes.Contexto.SaveChangesAsync();
        if (!escolher) return motivo.Id;
        Guid faseOrigem = await designacoes.Contexto.FasesCronograma.Where(f => f.Id == FaseId).Select(f => f.TipoFaseOrigemId).SingleAsync();
        Guid escolhaId = Guid.NewGuid();
        await designacoes.Contexto.Database.ExecuteSqlAsync($"INSERT INTO selecao.motivos_de_decisao_do_processo (id, processo_seletivo_id, motivo_de_decisao_origem_id, tipo, codigo, descricao, subclassificacao, sentido, tipo_fase_origem_id, versao_do_edital_de_entrada, created_at) SELECT {escolhaId}, {ProcessoId}, id, tipo, codigo, descricao, subclassificacao, sentido, {faseOrigem}, 1, now() FROM selecao.motivos_de_decisao WHERE id = {motivo.Id}");
        return motivo.Id;
    }

    internal async Task<IReadOnlyList<Guid>> CriarInscricoesAsync(int quantidade)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(quantidade);
        List<Guid> ids = [];
        for (int i = 0; i < quantidade; i++)
            ids.Add(await CriarInscricaoAsync());
        return ids;
    }

    internal async Task<IReadOnlyList<Guid>> CriarInscricoesEmLoteAsync(int quantidade)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(quantidade);
        Guid[] ids = Enumerable.Range(0, quantidade).Select(_ => Guid.NewGuid()).ToArray();
        designacoes.Contexto.Inscricoes.AddRange(ids.Select(CriarRegistro));
        await designacoes.Contexto.SaveChangesAsync();
        await InserirComprovantesEmLoteAsync(ids);
        return ids;
    }

    private InscricaoRecord CriarRegistro(Guid id) => new()
    {
        Id = id,
        ProcessoSeletivoId = ProcessoId,
        VersaoFormularioId = designacoes.VersaoId,
        CpfIndice = Guid.NewGuid().ToByteArray(),
        ContaId = id.ToString(),
        EmissorToken = TestAuthHandler.DefaultIssuer,
        Situacao = SituacaoInscricao.Enviada,
        NumeroInscricao = id.ToString("N")[..20],
        Revisao = 1,
        CreatedAt = DateTimeOffset.UtcNow,
    };

    private async Task InserirComprovantesEmLoteAsync(Guid[] ids)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("""
            INSERT INTO selecao.comprovantes_inscricao
                (id, inscricao_id, numero_inscricao, instante, hash_integridade, respostas, derivados, grupos, aceites, documentos, modalidades)
            SELECT gen_random_uuid(), id, left(replace(id::text, '-', ''), 20), now(), repeat('a', 64),
                '{}'::jsonb, '{}'::jsonb, '{}'::jsonb, '[]'::jsonb, '[]'::jsonb, @modalidades::jsonb
            FROM unnest(@ids::uuid[]) AS id
            """, conexao);
        comando.Parameters.AddWithValue("ids", ids);
        comando.Parameters.AddWithValue("modalidades", JsonSerializer.Serialize(new[] { new ModalidadeDeConcorrencia("AC", "Ampla concorrência", 1) }));
        await comando.ExecuteNonQueryAsync();
    }

    private async Task<Guid> CriarInscricaoAsync()
    {
        Guid id = Guid.NewGuid();
        string numero = id.ToString("N")[..20];
        designacoes.Contexto.Inscricoes.Add(new InscricaoRecord
        {
            Id = id,
            ProcessoSeletivoId = ProcessoId,
            VersaoFormularioId = designacoes.VersaoId,
            CpfIndice = Guid.NewGuid().ToByteArray(),
            ContaId = id.ToString(),
            EmissorToken = TestAuthHandler.DefaultIssuer,
            Situacao = SituacaoInscricao.Enviada,
            NumeroInscricao = numero,
            Revisao = 1,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await designacoes.Contexto.SaveChangesAsync();
        Guid comprovante = Guid.NewGuid();
        string hash = new('a', 64);
        string modalidades = JsonSerializer.Serialize(new[] { new ModalidadeDeConcorrencia("AC", "Ampla concorrência", 1) });
        await designacoes.Contexto.Database.ExecuteSqlAsync($"INSERT INTO selecao.comprovantes_inscricao (id, inscricao_id, numero_inscricao, instante, hash_integridade, respostas, derivados, grupos, aceites, documentos, modalidades) VALUES ({comprovante}, {id}, {numero}, now(), {hash}, '{{}}'::jsonb, '{{}}'::jsonb, '{{}}'::jsonb, '[]'::jsonb, '[]'::jsonb, {modalidades}::jsonb)");
        return id;
    }

    internal async Task<string> DiagnosticoDaInscricaoAsync(Guid inscricao)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("""
            SELECT i.situacao::text, c.modalidades::text, c.modalidades_segunda_opcao::text
            FROM selecao.inscricoes i
            LEFT JOIN LATERAL (SELECT modalidades, modalidades_segunda_opcao FROM selecao.comprovantes_inscricao
                WHERE inscricao_id = i.id ORDER BY instante DESC, id DESC LIMIT 1) c ON true
            WHERE i.id = @id
            """, conexao);
        comando.Parameters.AddWithValue("id", inscricao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        if (!await leitor.ReadAsync()) return "Inscrição não encontrada no banco.";
        return $"Situação: {leitor.GetValue(0)}; modalidades: {leitor.GetValue(1)}; modalidades da segunda opção: {leitor.GetValue(2)}";
    }

    internal async Task<HttpResponseMessage> PostarAsync(string corpoJson, string? idempotencyKey)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{ProcessoId}/fases/{FaseId}/bancas/{BancaId}/decisoes-da-homologacao", UriKind.Relative));
        pedido.Content = new StringContent(corpoJson, Encoding.UTF8, "application/json");
        if (idempotencyKey is not null) pedido.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }

    internal async Task<IReadOnlyList<LinhaDaDecisao>> LerDecisoesAsync()
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("SELECT inscricao_id, resultado, motivo_id, decidido_por_conta, texto_complementar_cifrado FROM selecao.decisoes_da_homologacao WHERE processo_seletivo_id = @processo", conexao);
        comando.Parameters.AddWithValue("processo", ProcessoId);
        return await LerLinhasAsync(comando);
    }

    private static async Task<IReadOnlyList<LinhaDaDecisao>> LerLinhasAsync(NpgsqlCommand comando)
    {
        List<LinhaDaDecisao> linhas = [];
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        while (await leitor.ReadAsync())
            linhas.Add(new(leitor.GetGuid(0), leitor.GetString(1), leitor.GetGuid(2), leitor.GetString(3), leitor.IsDBNull(4) ? null : leitor.GetFieldValue<byte[]>(4)));
        return linhas;
    }

    public async ValueTask DisposeAsync()
    {
        Guid[] ids = [MotivoDesfavoravelId, MotivoFavoravelId, MotivoNaoEscolhidoId];
        await designacoes.Contexto.MotivosDeDecisaoDoProcesso.Where(m => ids.Contains(m.MotivoDeDecisaoOrigemId)).ExecuteDeleteAsync();
        DbSet<DecisaoDaHomologacaoDaInscricao> decisoes = designacoes.Contexto.DecisoesDaHomologacao;
        await designacoes.Contexto.MotivosDeDecisao.Where(m => ids.Contains(m.Id) &&
            !decisoes.Any(d => d.MotivoId == m.Id)).ExecuteDeleteAsync();
        await designacoes.DisposeAsync();
    }
}

internal sealed record LinhaDaDecisao(Guid InscricaoId, string Resultado, Guid MotivoId, string Autoria, byte[]? TextoCifrado);
