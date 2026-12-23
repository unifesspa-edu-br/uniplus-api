namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

/// <summary>
/// O cenário tem, em cada processo, um julgamento da classificação deferido que corrige a nota de Matemática para 700, e o
/// julgamento seguinte, ainda sem decisão.
/// </summary>
[Trait("Category", "Integration")]
public sealed class NotasCorrigidasPorRecursoReaderTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    private const string DoSeguinte = "proposta_id={propostaDoSeguinte}; ";
    private const string Cifrado =
        "sentido=NULL; motivo_id=NULL; resultado_cifrado=decode('01', 'hex'); resultado_hmac=decode('02', 'hex')";

    [Fact(DisplayName = "A nota da proposta deferida aparece, com a decisão que a corrigiu, e a de outro processo não")]
    public async Task DecisaoFavoravel_TrazSoAsNotasDoProcesso()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);

        NotaCorrigidaPorRecurso corrigida = (await ListarAsync(cenario)).Should().ContainSingle().Subject;

        (corrigida.InscricaoId, corrigida.Edicao.Codigo, corrigida.Area.AreaCodigo, corrigida.Area.Nota)
            .Should().Be((cenario.Identificadores["inscricao"], "2025", AreaDoEnem.Matematica, 700m));
        corrigida.DecisaoId.Should().Be(await DecisaoDoJulgamentoAsync(cenario, cenario.Identificadores["julgamento"]));
    }

    [Theory(DisplayName = "A nota aparece no recurso contra o resultado inteiro e no recurso que aponta uma área do ENEM")]
    [InlineData("anterior_id={seguinte}; tipo_do_alvo=NULL; alvo=NULL")]
    [InlineData("anterior_id=NULL; tipo_do_alvo='AREA_ENEM'; alvo='REDACAO'")]
    public async Task AlvoDoJulgamento_ANotaAparece(string julgamentoContestado)
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        Guid julgamento = await IncluirJulgamentoDaRedacaoDecididoAsync(cenario, julgamentoContestado);

        NotaCorrigidaPorRecurso corrigida = (await ListarAsync(cenario))
            .Should().ContainSingle(static nota => nota.Area.AreaCodigo == AreaDoEnem.Redacao).Subject;

        corrigida.DecisaoId.Should().Be(await DecisaoDoJulgamentoAsync(cenario, julgamento));
    }

    [Fact(DisplayName = "Para quem não tinha resultado, a proposta deferida com as cinco áreas devolve as cinco")]
    public async Task PropostaComAsCincoAreas_TrazAsCinco()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        foreach (string area in AreaDoEnem.Todas.Where(static area => area != AreaDoEnem.Matematica))
        {
            await cenario.IncluirAsync("notas_da_proposta", $"area_codigo='{area}'");
        }

        IReadOnlyList<NotaCorrigidaPorRecurso> corrigidas = await ListarAsync(cenario);

        corrigidas.Select(static nota => nota.Area.AreaCodigo).Should().BeEquivalentTo(AreaDoEnem.Todas);
        corrigidas.Select(static nota => nota.DecisaoId).Distinct().Should().ContainSingle();
    }

    [Fact(DisplayName = "A nota de proposta devolvida, de proposta sem decisão ou de recurso indeferido não aparece")]
    public async Task SemDeferimento_NaoAparece()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        await cenario.IncluirAsync("notas_da_proposta", "proposta_id={propostaDevolvida}");
        await cenario.IncluirAsync("notas_da_proposta", DoSeguinte + "area_codigo='REDACAO'");
        (await ListarAsync(cenario)).Should().ContainSingle();

        await cenario.IncluirAsync("decisoes_de_recurso", "sentido='DESFAVORAVEL'");

        (await ListarAsync(cenario)).Should().ContainSingle().Which.Area.AreaCodigo.Should().Be(AreaDoEnem.Matematica);
    }

    [Theory(DisplayName = "Entre dois julgamentos deferidos vale a maior nota, e no empate a decisão mais antiga")]
    [InlineData(900, 900, "seguinte")]
    [InlineData(500, 700, "julgamento")]
    [InlineData(700, 700, "julgamento")]
    public async Task DoisJulgamentos_ValeAMaiorNota(int notaDoSeguinte, int esperada, string julgamento)
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        await cenario.IncluirAsync("notas_da_proposta", $"{DoSeguinte}area_codigo='MATEMATICA'; nota={notaDoSeguinte}");
        await cenario.IncluirAsync("decisoes_de_recurso");

        NotaCorrigidaPorRecurso corrigida = (await ListarAsync(cenario)).Should().ContainSingle().Subject;

        (corrigida.Area.Nota, corrigida.DecisaoId)
            .Should().Be((esperada, await DecisaoDoJulgamentoAsync(cenario, cenario.Identificadores[julgamento])));
    }

    [Fact(DisplayName = "A decisão cifrada de outro tipo de recurso no mesmo processo não impede a leitura")]
    public async Task DecisaoCifradaDeOutroTipo_NaoImpede()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        await IncluirHomologacaoDecididaECifradaAsync(cenario);

        (await ListarAsync(cenario)).Should().ContainSingle();
    }

    [Fact(DisplayName = "A decisão sobre nota sem o resultado em claro não some do cálculo em silêncio")]
    public async Task DecisaoCifradaDaClassificacao_Lanca()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        await cenario.IncluirAsync("notas_da_proposta", DoSeguinte + "area_codigo='REDACAO'");
        await cenario.IncluirAsync("decisoes_de_recurso", Cifrado);

        await FluentActions.Awaiting(() => ListarAsync(cenario)).Should().ThrowAsync<InvalidOperationException>();
    }

    private static async Task<IReadOnlyList<NotaCorrigidaPorRecurso>> ListarAsync(CenarioDoJulgamentoGravado cenario)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        return await new NotasCorrigidasPorRecursoReader(contexto).ListarAsync(cenario.Identificadores["processo"]);
    }

    // O leitor não lê os recursos do julgamento: bastam o julgamento, a proposta com a nota e a decisão.
    private static async Task<Guid> IncluirJulgamentoDaRedacaoDecididoAsync(CenarioDoJulgamentoGravado cenario, string julgamentoContestado)
    {
        (Guid julgamento, Guid encaminhamento, Guid proposta) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        await cenario.IncluirAsync("julgamentos_de_recurso", $"id='{julgamento}'; {julgamentoContestado}");
        await cenario.IncluirAsync("encaminhamentos_do_recurso", $"id='{encaminhamento}'; julgamento_id='{julgamento}'; numero=1");
        await cenario.IncluirAsync("propostas_do_julgamento",
            $"id='{proposta}'; julgamento_id='{julgamento}'; encaminhamento_id='{encaminhamento}'; numero=1");
        await cenario.IncluirAsync("notas_da_proposta", $"proposta_id='{proposta}'; area_codigo='{AreaDoEnem.Redacao}'");
        await cenario.IncluirAsync("decisoes_de_recurso", $"julgamento_id='{julgamento}'; proposta_id='{proposta}'");
        return julgamento;
    }

    private static async Task<Guid> DecisaoDoJulgamentoAsync(CenarioDoJulgamentoGravado cenario, Guid julgamentoId)
    {
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        return await contexto.DecisoesDeRecurso.Where(decisao => decisao.JulgamentoId == julgamentoId)
            .Select(decisao => decisao.Id).SingleAsync();
    }

    private static async Task IncluirHomologacaoDecididaECifradaAsync(CenarioDoJulgamentoGravado cenario)
    {
        (Guid julgamento, Guid encaminhamento, Guid proposta) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        await cenario.IncluirAsync("julgamentos_de_recurso", $"id='{julgamento}'; anterior_id=NULL; tipo_de_decisao='HOMOLOGACAO_DAS_INSCRICOES'");
        await cenario.IncluirAsync("recursos_do_julgamento", $"julgamento_id='{julgamento}'");
        await cenario.IncluirAsync("encaminhamentos_do_recurso", $"id='{encaminhamento}'; julgamento_id='{julgamento}'; numero=1");
        await cenario.IncluirAsync("propostas_do_julgamento",
            $"id='{proposta}'; julgamento_id='{julgamento}'; encaminhamento_id='{encaminhamento}'; numero=1; item_melhora=NULL; "
            + "resultado_cifrado=decode('01', 'hex'); resultado_hmac=decode('02', 'hex')");
        await cenario.IncluirAsync("decisoes_de_recurso", $"julgamento_id='{julgamento}'; proposta_id='{proposta}'; {Cifrado}");
    }
}
