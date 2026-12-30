namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

[Trait("Category", "Integration")]
public sealed class LeitorDosCalculosDaClassificacaoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private const string Item = "resultado-preliminar";

    [Fact(DisplayName = "A versão da configuração pertence ao cálculo pedido no processo e no item")]
    public async Task ObterVersaoDaConfiguracao_CalculoNoItem_DevolveVersao()
    {
        (CenarioDoCalculoDaClassificacao cenario, CalculoDaClassificacao calculo) =
            await GravarAsync(static inscricoes => ResultadosDaClassificacaoDeTeste.Concluida(inscricoes), ResultadosDaClassificacaoDeTeste.InscricoesDaConcluida);

        (await NoLeitorAsync(leitor => leitor.ObterVersaoDaConfiguracaoAsync(cenario.ProcessoId, Item, calculo.Id, CancellationToken.None)))
            .Should().Be(calculo.VersaoConfiguracaoId);
        (await NoLeitorAsync(leitor => leitor.ObterVersaoDaConfiguracaoAsync(cenario.ProcessoId, Item, Guid.CreateVersion7(), CancellationToken.None)))
            .Should().BeNull();
        (await NoLeitorAsync(leitor => leitor.ObterVersaoDaConfiguracaoAsync(cenario.ProcessoId, "resultado-definitivo", calculo.Id, CancellationToken.None)))
            .Should().BeNull();
    }

    [Fact(DisplayName = "No cálculo concluído, conta as remanejadas nas duas modalidades e cada pessoa da lista de espera uma vez por curso")]
    public async Task Obter_Concluido_ContaPorModalidade()
    {
        (CenarioDoCalculoDaClassificacao cenario, CalculoDaClassificacao calculo) =
            await GravarAsync(static inscricoes => ResultadosDaClassificacaoDeTeste.Concluida(inscricoes), ResultadosDaClassificacaoDeTeste.InscricoesDaConcluida);

        QuantidadesDoCalculo lido = (await NoLeitorAsync(leitor => leitor.ObterAsync(cenario.ProcessoId, Item, calculo.Id, CancellationToken.None)))!;

        lido.Totais.Should().Be(new TotaisDoCalculoDto(6, 4, 1, 1, 0, 0, 0));
        QuantidadesDaOferta oferta = lido.Ofertas.Should().ContainSingle().Which;
        (oferta.Situacao, oferta.PessoasNaListaDeEspera, oferta.EmpatesSemCriterio).Should().Be((SituacaoDaOfertaNoCalculo.Concluida, 1, 0));
        oferta.Modalidades.Select(static m => (m.Vagas.Modalidade, m.Vagas.Preenchidas, m.OcupadasPorOutraModalidade, m.PessoasEmVagaDeOutraModalidade, m.PessoasNaListaDeEspera))
            .Should().BeEquivalentTo([("AC", 2, 0, 0, 1), ("LI_EP", 1, 0, 1, 1), ("LB_Q", 1, 1, 0, 0)]);
    }

    [Fact(DisplayName = "No cálculo interrompido por empate, os totais não têm lista de espera, e o empate é contado no curso dele")]
    public async Task Obter_Interrompido_ContaOEmpate()
    {
        (CenarioDoCalculoDaClassificacao cenario, CalculoDaClassificacao calculo) =
            await GravarAsync(ResultadosDaClassificacaoDeTeste.Interrompida, ResultadosDaClassificacaoDeTeste.InscricoesDaInterrompida);

        QuantidadesDoCalculo lido = (await NoLeitorAsync(leitor => leitor.ObterAsync(cenario.ProcessoId, Item, calculo.Id, CancellationToken.None)))!;

        lido.Totais.Should().Be(new TotaisDoCalculoDto(3, 1, null, 0, 0, 2, 1));
        lido.Ofertas.Select(static oferta => (oferta.Situacao, oferta.EmpatesSemCriterio)).Should()
            .BeEquivalentTo([(SituacaoDaOfertaNoCalculo.InterrompidaPorEmpate, 1), (SituacaoDaOfertaNoCalculo.Concluida, 0)]);
    }

    [Fact(DisplayName = "O cálculo pedido por outro processo ou outro item não é encontrado nem entra na lista")]
    public async Task Ler_OutraOcorrencia_NaoEncontra()
    {
        (CenarioDoCalculoDaClassificacao cenario, CalculoDaClassificacao calculo) =
            await GravarAsync(static inscricoes => ResultadosDaClassificacaoDeTeste.Concluida(inscricoes), ResultadosDaClassificacaoDeTeste.InscricoesDaConcluida);

        foreach ((Guid processo, string item) in new[] { (Guid.CreateVersion7(), Item), (cenario.ProcessoId, "resultado-definitivo") })
        {
            (await NoLeitorAsync(leitor => leitor.ObterAsync(processo, item, calculo.Id, CancellationToken.None))).Should().BeNull();
            (await NoLeitorAsync(leitor => leitor.ContarAsync(processo, item, CancellationToken.None))).Should().Be(0);
            (await NoLeitorAsync(leitor => leitor.ListarAsync(processo, item, new(null, null, 10, PaginationDirection.Next), CancellationToken.None))).Itens.Should().BeEmpty();
        }
    }

    private async Task<(CenarioDoCalculoDaClassificacao Cenario, CalculoDaClassificacao Calculo)> GravarAsync(
        Func<Guid[], ClassificacaoCalculada> resultado, int quantidade)
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return (cenario, await cenario.GravarAsync(contexto, resultado(await cenario.InscreverAsync(contexto, quantidade))));
    }

    private async Task<T> NoLeitorAsync<T>(Func<LeitorDosCalculosDaClassificacao, Task<T>> ler)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await ler(new(contexto));
    }
}
