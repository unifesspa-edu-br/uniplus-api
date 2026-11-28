namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.ValueObjects;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoCronogramaDeFasesPeloEndpoint;

/// <summary>
/// A unidade que responde por cada fase do cronograma, pelo HTTP e contra Postgres real: o
/// cadastro de unidades é de outro módulo (ADR-0056), então só a costura inteira prova que a
/// fase guarda a cópia de id, sigla e nome, devolve-a na leitura e recusa a unidade que o
/// cadastro não tem.
/// </summary>
/// <remarks>
/// As duas fases usadas são de data definida na execução, o que dispensa o período e deixa o
/// assunto sendo só a unidade. A fase canônica pertence a um vocabulário fechado e está
/// semeada por migration.
/// </remarks>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
[Trait("Category", "OutboxCascading")]
public sealed class UnidadeResponsavelPorFaseEndpointTests
{
    private const string CodigoFaseDaChamada = "CHAMADA";
    private const string CodigoFaseDaListaDeEspera = "LISTA_ESPERA";

    private readonly CascadingFixture _fixture;

    public UnidadeResponsavelPorFaseEndpointTests(CascadingFixture ambienteDeTeste) => _fixture = ambienteDeTeste;

    [Fact(DisplayName = "Fases com unidades diferentes gravam a cópia de cada uma, e a leitura devolve id, sigla e nome por fase")]
    public async Task FasesComUnidadesDiferentes_GravamEDevolvemACopiaDeCadaUma()
    {
        Contexto ctx = await SemearAsync(nameof(FasesComUnidadesDiferentes_GravamEDevolvemACopiaDeCadaUma));
        Unidade ceps = await ctx.SemearUnidadeAsync("CEPS", "Centro de Processos Seletivos");
        Unidade cga = await ctx.SemearUnidadeAsync("CGA", "Centro de Gestão Acadêmica");

        HttpResponseMessage resposta = await ctx.PutCronogramaAsync(ceps.Id, cga.Id);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await AfirmarCopiasGravadasAsync(ctx, ceps, cga);
        await AfirmarCopiasLidasPelaApiAsync(ctx, ceps, cga);
    }

    [Fact(DisplayName = "O rascunho aceita fase sem unidade responsável, e a leitura a devolve nula")]
    public async Task RascunhoSemUnidadeResponsavel_AceitaELeituraDevolveNula()
    {
        Contexto ctx = await SemearAsync(nameof(RascunhoSemUnidadeResponsavel_AceitaELeituraDevolveNula));

        HttpResponseMessage resposta = await ctx.PutCronogramaAsync(null, null);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        IReadOnlyList<FaseCronogramaDto> lidas = await ctx.ObterFasesLidasPelaApiAsync();
        lidas.Should().OnlyContain(f => f.Cronograma.UnidadeResponsavel == null);
        (await ctx.ContarFasesComColunasDaUnidadeNulasAsync()).Should().Be(2);
    }

    [Fact(DisplayName = "Unidade que o cadastro não tem é recusada no campo da fase, com o código próprio")]
    public async Task UnidadeInexistente_Recusa422NoCampoDaFase()
    {
        Contexto ctx = await SemearAsync(nameof(UnidadeInexistente_Recusa422NoCampoDaFase));
        Unidade cga = await ctx.SemearUnidadeAsync("CGA", "Centro de Gestão Acadêmica");

        HttpResponseMessage resposta = await ctx.PutCronogramaAsync(cga.Id, Guid.CreateVersion7());

        await AfirmarRecusaDaUnidadeAsync(resposta, campo: "fases[1].unidadeResponsavelId");
        (await ctx.ObterFasesGravadasAsync()).Should().BeEmpty("a recusa não grava o cronograma");
    }

    [Fact(DisplayName = "Unidade excluída do cadastro é recusada como inexistente")]
    public async Task UnidadeExcluidaDoCadastro_Recusa422()
    {
        Contexto ctx = await SemearAsync(nameof(UnidadeExcluidaDoCadastro_Recusa422));
        Unidade extinta = await ctx.SemearUnidadeAsync("EXT", "Coordenação extinta");
        await ctx.ExcluirUnidadeAsync(extinta.Id);

        HttpResponseMessage resposta = await ctx.PutCronogramaAsync(extinta.Id, null);

        await AfirmarRecusaDaUnidadeAsync(resposta, campo: "fases[0].unidadeResponsavelId");
    }

    [Fact(DisplayName = "Mudar sigla e nome no cadastro depois de definir o cronograma não altera a cópia da fase")]
    public async Task MudancaNoCadastroDepoisDeDefinir_NaoAlteraACopiaDaFase()
    {
        Contexto ctx = await SemearAsync(nameof(MudancaNoCadastroDepoisDeDefinir_NaoAlteraACopiaDaFase));
        Unidade cga = await ctx.SemearUnidadeAsync("CGA", "Centro de Gestão Acadêmica");
        (await ctx.PutCronogramaAsync(cga.Id, null)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await ctx.RenomearUnidadeAsync(cga.Id, $"{cga.Sigla}X", "Centro de Gestão Acadêmica (renomeado)");

        IReadOnlyList<FaseCronogramaDto> lidas = await ctx.ObterFasesLidasPelaApiAsync();
        lidas[0].Cronograma.UnidadeResponsavel.Should().Be(new UnidadeResponsavelDto(cga.Id, cga.Sigla, cga.Nome));
    }

    [Fact(DisplayName = "No rascunho, definir o cronograma de novo atualiza a cópia da unidade pelo cadastro")]
    public async Task DefinirDeNovo_NoRascunho_AtualizaACopiaDaUnidade()
    {
        Contexto ctx = await SemearAsync(nameof(DefinirDeNovo_NoRascunho_AtualizaACopiaDaUnidade));
        Unidade cga = await ctx.SemearUnidadeAsync("CGA", "Centro de Gestão Acadêmica");
        (await ctx.PutCronogramaAsync(cga.Id, null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await ctx.RenomearUnidadeAsync(cga.Id, $"{cga.Sigla}X", "Centro de Gestão Acadêmica (renomeado)");

        (await ctx.PutCronogramaAsync(cga.Id, null)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        IReadOnlyList<FaseCronogramaDto> lidas = await ctx.ObterFasesLidasPelaApiAsync();
        lidas[0].Cronograma.UnidadeResponsavel!.Nome.Should().Be("Centro de Gestão Acadêmica (renomeado)");
        lidas[0].Cronograma.UnidadeResponsavel!.Sigla.Should().Be($"{cga.Sigla}X");
    }

    [Fact(DisplayName = "No rascunho, a unidade gravada que saiu do cadastro é recusada ao definir de novo")]
    public async Task DefinirDeNovo_NoRascunho_UnidadeExcluidaDepois_Recusa()
    {
        Contexto ctx = await SemearAsync(nameof(DefinirDeNovo_NoRascunho_UnidadeExcluidaDepois_Recusa));
        Unidade cga = await ctx.SemearUnidadeAsync("CGA", "Centro de Gestão Acadêmica");
        (await ctx.PutCronogramaAsync(cga.Id, null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await ctx.ExcluirUnidadeAsync(cga.Id);

        HttpResponseMessage resposta = await ctx.PutCronogramaAsync(cga.Id, null);

        await AfirmarRecusaDaUnidadeAsync(resposta, campo: "fases[0].unidadeResponsavelId");
    }

    private static async Task AfirmarCopiasGravadasAsync(Contexto ctx, Unidade primeira, Unidade segunda)
    {
        IReadOnlyList<FaseCronograma> gravadas = await ctx.ObterFasesGravadasAsync();
        gravadas[0].UnidadeResponsavel!.OrigemId.Should().Be(primeira.Id);
        gravadas[0].UnidadeResponsavel!.Codigo.Should().Be(primeira.Codigo);
        gravadas[0].UnidadeResponsavel!.Sigla.Should().Be(primeira.Sigla);
        gravadas[0].UnidadeResponsavel!.Nome.Should().Be(primeira.Nome);
        gravadas[1].UnidadeResponsavel!.OrigemId.Should().Be(segunda.Id);
    }

    private static async Task AfirmarCopiasLidasPelaApiAsync(Contexto ctx, Unidade primeira, Unidade segunda)
    {
        IReadOnlyList<FaseCronogramaDto> lidas = await ctx.ObterFasesLidasPelaApiAsync();
        lidas[0].Cronograma.UnidadeResponsavel.Should().Be(new UnidadeResponsavelDto(primeira.Id, primeira.Sigla, primeira.Nome));
        lidas[1].Cronograma.UnidadeResponsavel.Should().Be(new UnidadeResponsavelDto(segunda.Id, segunda.Sigla, segunda.Nome));
    }

    private static async Task AfirmarRecusaDaUnidadeAsync(HttpResponseMessage resposta, string campo)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        JsonElement erro = problema.RootElement.GetProperty("errors").EnumerateArray().Should().ContainSingle().Subject;
        erro.GetProperty("field").GetString().Should().Be(campo);
        erro.GetProperty("code").GetString()
            .Should().Be("uniplus.selecao.fase_cronograma.unidade_responsavel_nao_encontrada");
    }

    private async Task<Contexto> SemearAsync(string nome)
    {
        CascadingApiFactory api = _fixture.Factory;
        HttpClient client = api.CreateClient();
        Guid chamadaId = await ObterFaseCanonicaSemeadaAsync(api, CodigoFaseDaChamada);
        Guid listaDeEsperaId = await ObterFaseCanonicaSemeadaAsync(api, CodigoFaseDaListaDeEspera);
        Guid processoId = await SemearProcessoEmRascunhoAsync(
            api, $"PS unidade por fase — {nome}", Unifesspa.UniPlus.Selecao.Domain.Enums.OrigemCandidatos.ImportacaoExterna);

        return new Contexto(api, client, processoId, chamadaId, listaDeEsperaId);
    }

    private sealed record Contexto(
        CascadingApiFactory Api, HttpClient Client, Guid ProcessoId, Guid PrimeiraFaseCanonicaId, Guid SegundaFaseCanonicaId)
    {
        public async Task<HttpResponseMessage> PutCronogramaAsync(Guid? primeiraUnidadeId, Guid? segundaUnidadeId)
        {
            object[] fases =
            [
                Fase(1, PrimeiraFaseCanonicaId, primeiraUnidadeId),
                Fase(2, SegundaFaseCanonicaId, segundaUnidadeId),
            ];

            return await EnviarCronogramaAsync(Client, ProcessoId, fases).ConfigureAwait(false);
        }

        public async Task<IReadOnlyList<FaseCronograma>> ObterFasesGravadasAsync()
        {
            await using AsyncServiceScope scope = Api.Services.CreateAsyncScope();
            UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
            return await db.Set<FaseCronograma>().AsNoTracking()
                .Where(f => f.ProcessoSeletivoId == ProcessoId)
                .OrderBy(f => f.Ordem)
                .ToListAsync().ConfigureAwait(false);
        }

        public async Task<int> ContarFasesComColunasDaUnidadeNulasAsync()
        {
            await using AsyncServiceScope scope = Api.Services.CreateAsyncScope();
            UniPlusDbContext banco = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
            return await banco.Database.SqlQuery<int>($"""
                SELECT count(*)::integer AS "Value" FROM selecao.fases_cronograma
                WHERE processo_seletivo_id = {ProcessoId}
                  AND unidade_responsavel_origem_id IS NULL AND unidade_responsavel_codigo IS NULL
                  AND unidade_responsavel_sigla IS NULL AND unidade_responsavel_nome IS NULL
                """).SingleAsync().ConfigureAwait(false);
        }

        public async Task<IReadOnlyList<FaseCronogramaDto>> ObterFasesLidasPelaApiAsync()
        {
            ProcessoSeletivoDto processo = await LerProcessoPelaApiAsync(Client, ProcessoId).ConfigureAwait(false);
            return [.. processo.CronogramaFases.OrderBy(f => f.Cronograma.Ordem)];
        }

        public async Task<Unidade> SemearUnidadeAsync(string sigla, string nome)
        {
            string sufixo = Guid.CreateVersion7().ToString("N")[^8..];
            await using AsyncServiceScope scope = Api.Services.CreateAsyncScope();
            UniPlusDbContext org = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
            Unidade unidade = Unidade.Criar(
                nome,
                new IdentificadoresDaUnidade($"{sigla.ToLowerInvariant()}-{sufixo}", $"{sigla}{sufixo}", $"{sigla}-{sufixo}", null),
                new CidadeDaUnidade("1504208", "Marabá", "PA"),
                new VigenciaDaUnidade(new DateOnly(2020, 1, 1), null),
                null,
                TipoUnidade.Centro,
                true).Value!;
            org.Unidades.Add(unidade);
            await org.SaveChangesAsync().ConfigureAwait(false);
            return unidade;
        }

        public async Task ExcluirUnidadeAsync(Guid unidadeId)
        {
            await using AsyncServiceScope scope = Api.Services.CreateAsyncScope();
            UniPlusDbContext org = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
            Unidade unidade = await org.Unidades.SingleAsync(u => u.Id == unidadeId).ConfigureAwait(false);
            unidade.MarkAsDeleted("teste", DateTimeOffset.UtcNow);
            await org.SaveChangesAsync().ConfigureAwait(false);
        }

        public async Task RenomearUnidadeAsync(Guid unidadeId, string novaSigla, string novoNome)
        {
            await using AsyncServiceScope scope = Api.Services.CreateAsyncScope();
            UniPlusDbContext org = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
            Unidade unidade = await org.Unidades.SingleAsync(u => u.Id == unidadeId).ConfigureAwait(false);
            unidade.Atualizar(
                novoNome,
                new MudancaDeIdentificadores(new IdentificadoresDaUnidade(unidade.Slug.Valor, novaSigla, unidade.Codigo, unidade.Alias), new DateOnly(2026, 10, 28), "Renomeada pelo cadastro"),
                new CidadeDaUnidade(unidade.CidadeCodigoIbge, unidade.CidadeNome, unidade.CidadeUf),
                unidade.VigenciaFim,
                unidade.UnidadeSuperiorId,
                unidade.Tipo,
                unidade.UnidadeAcademica)
                .IsSuccess.Should().BeTrue();
            await org.SaveChangesAsync().ConfigureAwait(false);
        }

        private static object Fase(int ordem, Guid faseCanonicaId, Guid? unidadeResponsavelId) => new
        {
            ordem,
            faseCanonicaId,
            inicio = (DateTimeOffset?)null,
            fim = (DateTimeOffset?)null,
            produtos = Array.Empty<object>(),
            emiteParecerIndividual = false,
            noMesmoMomentoDaAnterior = false,
            bancasRequeridas = Array.Empty<object>(),
            regraRecurso = (object?)null,
            unidadeResponsavelId,
        };
    }
}
