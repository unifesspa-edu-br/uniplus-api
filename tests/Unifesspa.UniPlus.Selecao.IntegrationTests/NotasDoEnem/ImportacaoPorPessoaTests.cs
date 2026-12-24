namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

[Collection(CascadingCollection.Name)]
public sealed class ImportacaoPorPessoaTests(CascadingFixture fixture)
{
    private readonly ApoioDaImportacaoDeNotasDeTeste _apoio = new(fixture);

    [Fact]
    public async Task Importar_PartesDaEdicao_MantemNotasDeTodos()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0, 1, 2, 3);
        using HttpClient client = fixture.Factory.CreateClient();
        await ImportarAsync(client, cenario, Bytes([Linha(Pessoas[0], 1), Linha(Pessoas[1], 2)]));
        await ImportarAsync(client, cenario, Arquivo(2));

        IReadOnlyList<LancamentoVigente> notas = await NotasAsync(cenario);
        notas.Should().HaveCount(15);
        notas.Select(n => n.InscricaoId).Distinct().Should().BeEquivalentTo([cenario.Inscricoes[0], cenario.Inscricoes[1], cenario.Inscricoes[2]]);
        AvaliacoesDaEtapaLidas lidas = await AvaliacoesAsync(cenario);
        lidas.Apuradas.Should().NotContain(a => a.InscricaoId == cenario.Inscricoes[3]);
        lidas.Conflitos.Should().NotContain(c => c.InscricaoId == cenario.Inscricoes[3]);
    }

    [Fact]
    public async Task Importar_ReprocessamentoIndividual_AtualizaSomenteAPessoa()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0, 1);
        using HttpClient client = fixture.Factory.CreateClient();
        await ImportarAsync(client, cenario, Bytes([Linha(Pessoas[0], 1), Linha(Pessoas[1], 2)]));
        await ImportarAsync(client, cenario, Bytes([Linha(Pessoas[0], 1, ["700", "700", "700", "700", "700"])]));

        IReadOnlyList<LancamentoVigente> notas = await NotasAsync(cenario);
        notas.Where(n => n.InscricaoId == cenario.Inscricoes[0]).Should().HaveCount(5).And.OnlyContain(n => n.Nota == 700m);
        notas.Where(n => n.InscricaoId == cenario.Inscricoes[1]).Should().HaveCount(5).And.Contain(n => n.Nota != 700m);
    }

    [Fact]
    public async Task Importar_ArquivoAnteriorRepetido_NaoDesfazAAtualizacaoPosterior()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0);
        using HttpClient client = fixture.Factory.CreateClient();
        byte[] arquivo = Arquivo(0);
        Guid primeiro = await IdDoLoteAsync(await ImportarAsync(client, cenario, arquivo));
        await ImportarAsync(client, cenario, Bytes([Linha(Pessoas[0], 1, ["700", "700", "700", "700", "700"])]));
        HttpResponseMessage repetido = await ImportarAsync(client, cenario, arquivo);

        repetido.StatusCode.Should().Be(HttpStatusCode.OK);
        (await IdDoLoteAsync(repetido)).Should().Be(primeiro);
        (await NotasAsync(cenario)).Should().HaveCount(5).And.OnlyContain(n => n.Nota == 700m);
        (await QuantidadeDeLotesAsync(client, cenario)).Should().Be(2);
    }

    [Fact]
    public async Task Importar_ConflitoPosterior_EscondeNotaAntigaSomenteDaPessoa()
    {
        Cenario cenario = await _apoio.NovoCenarioAsync(0, 1);
        using HttpClient client = fixture.Factory.CreateClient();
        await ImportarAsync(client, cenario, Bytes([Linha(Pessoas[0], 1), Linha(Pessoas[1], 2)]));
        await ImportarAsync(client, cenario, Bytes([Linha(Pessoas[0], 1), Linha(Pessoas[0], 1, ["700", "700", "700", "700", "700"])]));

        (await NotasAsync(cenario)).Should().HaveCount(5).And.OnlyContain(n => n.InscricaoId == cenario.Inscricoes[1]);
        AvaliacoesDaEtapaLidas lidas = await AvaliacoesAsync(cenario);
        lidas.Apuradas.Should().NotContain(a => a.InscricaoId == cenario.Inscricoes[0]);
        lidas.Conflitos.Should().ContainSingle(c => c.InscricaoId == cenario.Inscricoes[0]);
    }

    private async Task<IReadOnlyList<LancamentoVigente>> NotasAsync(Cenario cenario)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        ILancamentosDeNotaReader leitor = scope.ServiceProvider.GetRequiredService<ILancamentosDeNotaReader>();
        return await leitor.ListarVigentesAsync(cenario.Processo.EtapaDoEnemId, [.. cenario.Inscricoes.Values]);
    }

    private async Task<AvaliacoesDaEtapaLidas> AvaliacoesAsync(Cenario cenario)
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        IAvaliacoesDaEtapaReader leitor = scope.ServiceProvider.GetRequiredService<IAvaliacoesDaEtapaReader>();
        return await leitor.ListarAsync(cenario.Processo.EtapaDoEnemId, [.. cenario.Inscricoes.Values]);
    }
}
