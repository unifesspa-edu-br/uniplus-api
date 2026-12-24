namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

[Trait("Category", "Integration")]
public sealed class CalculosDaClassificacaoRepositoryTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "O cálculo concluído volta do banco igual ao gravado, com a vaga remanejada, a lista de espera e as causas de eliminação")]
    public async Task Adicionar_Concluido_VoltaIgual()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext gravacao = fixture.CreateDbContext();
        CalculoDaClassificacao gravado = await cenario.GravarConcluidoAsync(gravacao);

        CalculoDaClassificacao lido = await LerAsync(gravado.Id);

        lido.Should().BeEquivalentTo(gravado);
        ParticipacaoNoCalculo[] participacoes = [.. lido.Ofertas.Single().Participacoes];
        participacoes.Should().ContainSingle(static p => p.Vaga != null && p.Vaga.ModalidadeDaVaga == "LB_Q" && p.Vaga.ModalidadeUtilizada == "LI_EP");
        participacoes.Where(static p => p.Desempate is not null).Select(static p => (p.Posicao, p.Desempate!.Ordem, p.Desempate.Codigo, p.Desempate.Versao, p.Desempate.AreaDoEnem))
            .Should().BeEquivalentTo([(4, 1, "DESEMPATE_MAIOR_NOTA_AREA_ENEM", "v1", "MATEMATICA"), (5, 2, "DESEMPATE_MAIOR_IDADE", "v1", (string?)null)]);
        participacoes.SelectMany(static p => p.Colocacoes).Select(static c => (c.Modalidade, c.Colocacao)).Should().BeEquivalentTo([("AC", 1), ("LI_EP", 1)]);
        participacoes.Single(static p => p.Situacao == SituacaoDaParticipacao.Eliminada).Edicoes
            .Select(static e => (e.Situacao, e.FaltouARedacao, e.Eliminacoes.Count)).Should().BeEquivalentTo(
                [(SituacaoDaEdicaoComparada.Eliminada, true, 2), (SituacaoDaEdicaoComparada.SemResultado, false, 1)]);
    }

    [Fact(DisplayName = "O cálculo interrompido por empate volta do banco igual ao gravado, com a disputa e sem lista de espera")]
    public async Task Adicionar_InterrompidoPorEmpate_VoltaIgual()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext gravacao = fixture.CreateDbContext();
        Guid[] inscricoes = await cenario.InscreverAsync(gravacao, ResultadosDaClassificacaoDeTeste.InscricoesDaInterrompida);
        CalculoDaClassificacao gravado = await cenario.GravarAsync(gravacao, ResultadosDaClassificacaoDeTeste.Interrompida(inscricoes));

        CalculoDaClassificacao lido = await LerAsync(gravado.Id);

        lido.Should().BeEquivalentTo(gravado);
        lido.Situacao.Should().Be(SituacaoDoCalculo.InterrompidoPorEmpate);
        ParticipacaoNoCalculo[] participacoes = [.. lido.Ofertas.SelectMany(static oferta => oferta.Participacoes)];
        participacoes.Where(static p => p.EmDisputaPelaUltimaVaga).Select(static p => p.InscricaoId).Should().BeEquivalentTo(inscricoes[..2]);
        participacoes.SelectMany(static p => p.Colocacoes).Should().BeEmpty();
    }

    [Fact(DisplayName = "Se o banco recusa uma linha de uma inscrição, nada do cálculo fica gravado")]
    public async Task Adicionar_InscricaoInexistente_NaoGravaNada()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext gravacao = fixture.CreateDbContext();
        Guid[] inscricoes = await cenario.InscreverAsync(gravacao, ResultadosDaClassificacaoDeTeste.InscricoesDaConcluida);
        inscricoes[^1] = Guid.CreateVersion7();
        CalculoDaClassificacao calculo = cenario.Registrar(ResultadosDaClassificacaoDeTeste.Concluida(inscricoes));
        new CalculosDaClassificacaoRepository(gravacao).Adicionar(calculo);

        DbUpdateException erro = (await FluentActions.Awaiting(() => gravacao.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>()).Which;

        erro.InnerException.Should().BeOfType<PostgresException>().Which.ConstraintName.Should()
            .BeOneOf("fk_participacoes_na_classificacao_inscricao", "fk_inscricoes_no_calculo_inscricao");
        foreach (string tabela in CenarioDoCalculoDaClassificacao.Tabelas)
            (await ContarAsync(tabela, calculo.Id)).Should().Be(0, $"a tabela {tabela} não pode guardar parte de um cálculo");
    }

    private async Task<CalculoDaClassificacao> LerAsync(Guid id)
    {
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        return await CenarioDoCalculoDaClassificacao.LerAsync(leitura, id);
    }

    private async Task<long> ContarAsync(string tabela, Guid calculoId)
    {
        string coluna = tabela == "calculos_da_classificacao" ? "id" : "calculo_id";
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new($"SELECT count(*) FROM selecao.{tabela} WHERE {coluna} = @id", conexao);
        comando.Parameters.AddWithValue("id", calculoId);
        return (long)(await comando.ExecuteScalarAsync() ?? throw new InvalidOperationException("Contagem ausente."));
    }
}
