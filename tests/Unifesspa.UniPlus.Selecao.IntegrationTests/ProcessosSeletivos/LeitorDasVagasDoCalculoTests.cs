namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

[Trait("Category", "Integration")]
public sealed class LeitorDasVagasDoCalculoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "A leitura traz a versão do edital, quem ocupou vaga, na ordem do preenchimento, e as vagas somadas do curso")]
    public async Task Ler_CalculoConcluido_QuemOcupouVagaEVagasDoCurso()
    {
        Gravado gravado = await GravarAsync();

        VagasDoCalculo lido = (await NoLeitorAsync(leitor => leitor.LerAsync(gravado.ProcessoId, gravado.Calculo.Id)))!;

        (lido.VersaoConfiguracaoId, lido.Situacao).Should().Be((gravado.VersaoId, SituacaoDoCalculo.Concluido));
        lido.CalculadoEm.Should().BeCloseTo(gravado.Calculo.CalculadoEm, TimeSpan.FromMilliseconds(1));
        lido.Classificados.Should().Equal(
            new(gravado.Inscricoes[0], gravado.CursoId, "AC", "AC", 1, 1, 805m, true),
            new(gravado.Inscricoes[1], gravado.CursoId, "AC", "AC", 2, 2, 800m, false),
            new(gravado.Inscricoes[2], gravado.CursoId, "LI_EP", "LI_EP", 3, 3, 750m, false),
            new(gravado.Inscricoes[3], gravado.CursoId, "LI_EP", "LB_Q", 4, 4, 750m, false));
        lido.Cursos.Should().Equal(new VagasDoCursoNoCalculo(gravado.CursoId, 4, 0));
    }

    [Fact(DisplayName = "O cálculo inexistente e o de outro processo não são lidos")]
    public async Task Ler_CalculoForaDoProcesso_Nulo()
    {
        Gravado gravado = await GravarAsync();

        (await NoLeitorAsync(leitor => leitor.LerAsync(Guid.CreateVersion7(), gravado.Calculo.Id))).Should().BeNull();
        (await NoLeitorAsync(leitor => leitor.LerAsync(gravado.ProcessoId, Guid.CreateVersion7()))).Should().BeNull();
    }

    [Fact(DisplayName = "As modalidades são as que cada pessoa informada tinha no curso, com vaga ou sem; quem não participa do curso não consta")]
    public async Task Modalidades_PessoasInformadas_AsDoCurso()
    {
        Gravado gravado = await GravarAsync();
        Guid[] pedidas = [gravado.Inscricoes[0], gravado.Inscricoes[4], Guid.CreateVersion7()];

        (await NoLeitorAsync(leitor => leitor.ModalidadesAsync(gravado.Calculo.Id, gravado.CursoId, pedidas)))
            .Should().BeEquivalentTo(new Dictionary<Guid, IReadOnlyList<string>> { [pedidas[0]] = ["AC"], [pedidas[1]] = ["AC", "LI_EP"] });
        (await NoLeitorAsync(leitor => leitor.ModalidadesAsync(gravado.Calculo.Id, Guid.CreateVersion7(), pedidas))).Should().BeEmpty();
    }

    [Fact(DisplayName = "Das inscrições informadas, só as que participam do cálculo voltam")]
    public async Task InscricoesDoCalculo_ComUmaDeFora_SoAsDele()
    {
        Gravado gravado = await GravarAsync();

        (await NoLeitorAsync(leitor => leitor.InscricoesDoCalculoAsync(gravado.Calculo.Id, [gravado.Inscricoes[5], Guid.CreateVersion7()])))
            .Should().Equal(gravado.Inscricoes[5]);
    }

    private async Task<Gravado> GravarAsync()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid[] inscricoes = await cenario.InscreverAsync(contexto, ResultadosDaClassificacaoDeTeste.InscricoesDaConcluida);
        CalculoDaClassificacao calculo = await cenario.GravarAsync(contexto, ResultadosDaClassificacaoDeTeste.Concluida(inscricoes));
        return new(cenario.ProcessoId, cenario.VersaoId, calculo, inscricoes);
    }

    private async Task<T> NoLeitorAsync<T>(Func<LeitorDasVagasDoCalculo, Task<T>> ler)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await ler(new LeitorDasVagasDoCalculo(contexto));
    }

    private sealed record Gravado(Guid ProcessoId, Guid VersaoId, CalculoDaClassificacao Calculo, Guid[] Inscricoes)
    {
        internal Guid CursoId => Calculo.Ofertas.Single().OfertaCursoOrigemId;
    }
}
