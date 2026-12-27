namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ResultadosDasAvaliacoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DecisoesPublicadasNoBancoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact(DisplayName = "A decisão de outro prazo não aparece sem publicação do seu julgamento")]
    public async Task ListarDecisoes_DoisPrazosComUmDefinitivo_MostraSomenteAJulgadaNoDefinitivo()
    {
        CenarioDoRecursoGravado primeiroPrazo = await CenarioDoRecursoGravado.CriarAsync(fixture);
        CenarioDoRecursoGravado segundoPrazo = await (await primeiroPrazo.EmOutroPrazoAsync()).ComOutraPessoaAsync(PersonasDeTeste.KevinCarvalho);
        Guid fase = Guid.CreateVersion7();
        CenarioDoJulgamentoEmCurso primeiro = await CriarJulgamentoAsync(primeiroPrazo, fase);
        await primeiroPrazo.ExecutarAsync($"UPDATE selecao.bancas SET chave_local = 'primeira_banca' WHERE id = '{primeiro.BancaId}'");
        CenarioDoJulgamentoEmCurso segundo = await CriarJulgamentoAsync(segundoPrazo, fase);
        Guid primeiroJulgamento = await primeiro.AbrirEDecidirAsync();
        Guid segundoJulgamento = await segundo.AbrirEDecidirAsync();
        DadosDoDefinitivo definitivo = new(primeiro, Guid.CreateVersion7(), Guid.Empty, primeiroJulgamento);
        await primeiroPrazo.ExecutarAsync(definitivo.PublicarSemChamada(true) + ";" + definitivo.InserirSemChamada());
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        JulgamentosDoDefinitivoRepository repositorio = new(contexto, fixture.Encryption, fixture.BlindIndex);
        await ConferirPublicacaoAsync(repositorio, primeiro, segundo, primeiroJulgamento);
        await ConferirPrazosAsync(repositorio, primeiro, segundo, primeiroJulgamento, segundoJulgamento);
    }

    private Task<CenarioDoJulgamentoEmCurso> CriarJulgamentoAsync(CenarioDoRecursoGravado recurso, Guid fase) =>
        CenarioDoJulgamentoEmCurso.CriarAsync(fixture.CreateDbContext, fixture.Encryption, fixture.BlindIndex, recurso.Prazo, recurso.Inscricao, fase);

    private static async Task ConferirPublicacaoAsync(JulgamentosDoDefinitivoRepository repositorio,
        CenarioDoJulgamentoEmCurso primeiro, CenarioDoJulgamentoEmCurso segundo, Guid julgamento)
    {
        (await repositorio.ListarDecisoesPublicadasAsync(primeiro.Apresentado.Id, [primeiro.Apresentado.Decisoes[0].Id]))
            .Should().ContainSingle().Which.JulgamentoId.Should().Be(julgamento);
        (await repositorio.ListarDecisoesPublicadasAsync(segundo.Apresentado.Id, [segundo.Apresentado.Decisoes[0].Id]))
            .Should().BeEmpty();
    }

    private static async Task ConferirPrazosAsync(JulgamentosDoDefinitivoRepository repositorio,
        CenarioDoJulgamentoEmCurso primeiro, CenarioDoJulgamentoEmCurso segundo, Guid primeiroJulgamento, Guid segundoJulgamento)
    {
        Guid primeiroPrazo = primeiro.Apresentado.PrazoDeRecursoId;
        Guid segundoPrazo = segundo.Apresentado.PrazoDeRecursoId;
        (await repositorio.ListarDecididosDosPrazosAsync([primeiroPrazo, segundoPrazo])).Should().BeEquivalentTo(
            new (Guid InscricaoId, Guid JulgamentoId, Guid? ChamadaId)[]
            { (primeiro.Apresentado.InscricaoId, primeiroJulgamento, null), (segundo.Apresentado.InscricaoId, segundoJulgamento, null) });
        (await repositorio.ListarDecididosDosPrazosAsync([primeiroPrazo])).Should().Equal((primeiro.Apresentado.InscricaoId, primeiroJulgamento, null));
        (await repositorio.ListarDecididosDosPrazosAsync([segundoPrazo])).Should().Equal((segundo.Apresentado.InscricaoId, segundoJulgamento, null));
    }

    [Fact(DisplayName = "Duas publicações do mesmo julgamento devolvem uma decisão com a data da primeira registrada")]
    public async Task ListarDecisoes_DuasPublicacoes_DevolveADataDaPrimeiraRegistrada()
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(fixture, TipoMotivoDeDecisao.Classificacao);
        Guid julgamento = await cenario.AbrirEDecidirAsync();
        DadosDoDefinitivo primeiro = new(cenario, Guid.CreateVersion7(), Guid.Empty, julgamento);
        DadosDoDefinitivo segundo = primeiro with { Ato = Guid.CreateVersion7() };
        Guid fase = Guid.CreateVersion7();
        await PublicarAsync(primeiro, fase, "2030-01-10T21:00:00Z", 1);
        await PublicarAsync(segundo, fase, "2030-01-09T21:00:00Z", 2, substituido: primeiro.Ato);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();

        IReadOnlyList<DecisaoPublicadaDoRecurso> decisoes = await new JulgamentosDoDefinitivoRepository(contexto, fixture.Encryption, fixture.BlindIndex)
            .ListarDecisoesPublicadasAsync(cenario.Apresentado.Id, [cenario.Apresentado.Decisoes[0].Id]);

        decisoes.Should().ContainSingle().Which.PublicadaEm.Should().Be(new DateTimeOffset(2030, 1, 10, 21, 0, 0, TimeSpan.Zero));
    }

    private static async Task PublicarAsync(DadosDoDefinitivo dados, Guid fase, string data, int ciclo, Guid? substituido = null)
    {
        Guid processo = dados.Cenario.Apresentado.ProcessoSeletivoId;
        string anterior = substituido is { } id ? $"'{id}'" : "NULL";
        string publicacao = $"""
            INSERT INTO selecao.atos_do_processo
                (id, processo_seletivo_id, tipo_codigo, tipo_nome, assinante, data_do_ato, publicado_em,
                 identificador_no_endereco_web_da_unidade_administradora, identificador_legivel_do_processo,
                 documento_principal_id, created_at, item_do_edital, ciclo_do_item, publicacao_substituida_id)
            SELECT '{dados.Ato}', '{processo}', 'RESULTADO', 'Resultado', 'Responsável', current_date, '{data}',
                'uni', 'processo', id, '{data}', 'fase:{fase}|RESULTADO|DEFINITIVO', {ciclo}, {anterior}
            FROM selecao.documentos_a_publicar WHERE processo_seletivo_id = '{processo}' LIMIT 1;
            """;
        await dados.Cenario.ExecutarAsync(publicacao + dados.InserirSemChamada());
    }
}
