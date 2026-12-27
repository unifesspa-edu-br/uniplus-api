namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

[Trait("Category", "Integration")]
public sealed class LeitorDoCalculoInteiroTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "O cálculo volta com todas as partes que foram gravadas, sem ficar rastreado")]
    public async Task Ler_CalculoConcluido_TrazTodasAsPartes()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext gravacao = fixture.CreateDbContext();
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        CalculoDaClassificacao gravado = await cenario.GravarConcluidoAsync(gravacao);

        CalculoDaClassificacao lido = (await new LeitorDoCalculoInteiro(leitura).LerAsync(cenario.ProcessoId, gravado.Id))!;

        lido.Should().BeEquivalentTo(gravado);
        ParticipacaoNoCalculo[] participacoes = [.. lido.Ofertas.SelectMany(static oferta => oferta.Participacoes)];
        lido.Ofertas.Should().OnlyContain(static oferta => oferta.Vagas.Count > 0);
        participacoes.Should().Contain(static participacao => participacao.Vaga != null).And.Contain(static participacao => participacao.Colocacoes.Count > 0);
        participacoes.SelectMany(static participacao => participacao.Edicoes).Should().Contain(static edicao => edicao.Eliminacoes.Count > 0);
        leitura.ChangeTracker.Entries().Should().BeEmpty();
    }

    [Fact(DisplayName = "O cálculo de outro processo, ou que não existe, não é lido")]
    public async Task Ler_CalculoDeOutroProcesso_DevolveNulo()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        CalculoDaClassificacao gravado = await cenario.GravarConcluidoAsync(contexto);
        LeitorDoCalculoInteiro leitor = new(contexto);

        (await leitor.LerAsync(Guid.CreateVersion7(), gravado.Id)).Should().BeNull();
        (await leitor.LerAsync(cenario.ProcessoId, Guid.CreateVersion7())).Should().BeNull();
    }
}
