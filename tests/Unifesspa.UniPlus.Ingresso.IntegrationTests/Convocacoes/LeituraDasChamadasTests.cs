namespace Unifesspa.UniPlus.Ingresso.IntegrationTests.Convocacoes;

using AwesomeAssertions;

using Infrastructure;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Kernel.Pagination;

[Collection(IngressoComPostgres.Name)]
public sealed class LeituraDasChamadasTests(MonolitoPostgresFixture fixture)
{
    [Fact(DisplayName = "Os convocados seguem o curso, a modalidade e a posição, de uma página à outra")]
    public async Task ListarConvocados_DuasPaginas_SegueAOrdem()
    {
        Chamada chamada = new ChamadaDeTeste().Construir();
        Guid[] esperada = ConvocarForaDeOrdem(chamada);
        await GravarAsync(chamada);

        PaginaDeConvocados primeira = await LerAsync(leitor => leitor.ListarConvocadosAsync(
            chamada.Id, null, null, 2, PaginationDirection.Next));
        PaginaDeConvocados segunda = await LerAsync(leitor => leitor.ListarConvocadosAsync(
            chamada.Id, primeira.Proximo!.Value.SortKey, primeira.Proximo.Value.Id, 2, PaginationDirection.Next));

        primeira.Itens.Concat(segunda.Itens).Select(item => item.Id).Should().Equal(esperada);
        primeira.Itens.Concat(segunda.Itens).Should().OnlyContain(item => item.Tipo == TipoDaConvocacao.Vaga);
        segunda.Proximo.Should().BeNull();
    }

    [Fact(DisplayName = "A lista é só a da fase do processo, por número, e conta sem a convocação excluída")]
    public async Task Listar_FaseDoProcesso_DevolveOTotalDeCadaChamada()
    {
        Chamada segunda = new ChamadaDeTeste { Numero = 2 }.Construir();
        Chamada primeira = new ChamadaDeTeste { ProcessoSeletivoId = segunda.ProcessoSeletivoId }.Construir();
        Chamada deOutraFase = new ChamadaDeTeste { ProcessoSeletivoId = segunda.ProcessoSeletivoId, FaseChave = "matricula" }.Construir();
        Convocar(primeira, 1);
        Convocar(primeira, 2).MarkAsDeleted("teste", ChamadaDeTeste.Publicacao);
        await GravarAsync(segunda, primeira, deOutraFase);

        IReadOnlyList<ResumoDaChamada> lidas = await LerAsync(leitor => leitor.ListarAsync(
            primeira.ProcessoSeletivoId, primeira.FaseChave));

        lidas.Select(resumo => (resumo.Id, resumo.TotalDeConvocados)).Should().Equal((primeira.Id, 1), (segunda.Id, 0));
    }

    // Grava fora da ordem esperada, e devolve os identificadores na ordem em que a consulta os entrega.
    private static Guid[] ConvocarForaDeOrdem(Chamada chamada)
    {
        CopiaDaOfertaDeCurso direito = Oferta("DIREITO_MARABA");
        CopiaDaOfertaDeCurso engenharia = Oferta("ENGENHARIA_CIVIL_MARABA");

        Convocacao quarta = Convocar(chamada, 1, engenharia, "AC");
        Convocacao terceira = Convocar(chamada, 1, direito, "LB_PPI");
        Convocacao segunda = Convocar(chamada, 2, direito, "AC");
        Convocacao primeira = Convocar(chamada, 1, direito, "AC");

        return [primeira.Id, segunda.Id, terceira.Id, quarta.Id];
    }

    private static CopiaDaOfertaDeCurso Oferta(string codigo) => CopiaDaOfertaDeCurso.Criar(
        codigo, "Curso de teste", "Bacharelado", "Unidade de Marabá", "Marabá", "REGULAR", ["MATUTINO"]).Value!;

    private static Convocacao Convocar(Chamada chamada, int posicao) =>
        chamada.Convocar(Guid.NewGuid(), posicao, new GrupoDeVagasDeOrigemDeTeste().Construir(), TipoDaConvocacao.Vaga);

    private static Convocacao Convocar(Chamada chamada, int posicao, CopiaDaOfertaDeCurso oferta, string modalidade) =>
        chamada.Convocar(
            Guid.NewGuid(), posicao,
            new GrupoDeVagasDeOrigemDeTeste { Oferta = oferta, ModalidadeCodigo = modalidade }.Construir(),
            TipoDaConvocacao.Vaga);

    private async Task GravarAsync(params Chamada[] chamadas)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        contexto.AddRange(chamadas);
        await contexto.SaveChangesAsync();
    }

    private async Task<T> LerAsync<T>(Func<IChamadasDaFaseReader, Task<T>> leitura)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();

        return await leitura(escopo.ServiceProvider.GetRequiredService<IChamadasDaFaseReader>());
    }
}
