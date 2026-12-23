namespace Unifesspa.UniPlus.Ingresso.IntegrationTests.Convocacoes;

using AwesomeAssertions;

using Infrastructure;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(IngressoComPostgres.Name)]
public sealed class LeituraDasConvocacoesTests(MonolitoPostgresFixture fixture)
{
    [Fact]
    public async Task DaInscricao_DuasChamadas_DevolveAsDuasComOQueAChamadaDefine()
    {
        Guid inscricaoId = Guid.NewGuid();
        // A segunda é criada antes, para que a ordem de gravação não coincida com a esperada.
        Chamada segunda = new ChamadaDeTeste { Numero = 2 }.Construir();
        Chamada primeira = new ChamadaDeTeste { ProcessoSeletivoId = segunda.ProcessoSeletivoId }.Construir();
        Convocacao naPrimeira = Convocar(primeira, inscricaoId, new GrupoDeVagasDeOrigemDeTeste().Construir());
        Convocacao naSegunda = Convocar(segunda, inscricaoId, new GrupoDeVagasDeOrigemDeTeste { ModalidadeCodigo = "OUTRA" }.Construir());
        Convocar(segunda, Guid.NewGuid(), new GrupoDeVagasDeOrigemDeTeste().Construir());
        await GravarAsync(primeira, segunda);

        IReadOnlyList<ConvocacaoView> lidas = await LerAsync(inscricaoId);

        lidas.Should().Equal(Esperada(primeira, naPrimeira), Esperada(segunda, naSegunda));
    }

    [Fact]
    public async Task DaInscricao_NumeroMenorPublicadoDepois_OrdenaPelaPublicacao()
    {
        Guid inscricaoId = Guid.NewGuid();
        Chamada publicadaDepois = new ChamadaDeTeste { Numero = 1, DataPublicacao = ChamadaDeTeste.Publicacao.AddHours(1) }.Construir();
        Chamada publicadaAntes = new ChamadaDeTeste { Numero = 2 }.Construir();
        Convocar(publicadaDepois, inscricaoId, new GrupoDeVagasDeOrigemDeTeste().Construir());
        Convocar(publicadaAntes, inscricaoId, new GrupoDeVagasDeOrigemDeTeste().Construir());
        await GravarAsync(publicadaDepois, publicadaAntes);

        IReadOnlyList<ConvocacaoView> lidas = await LerAsync(inscricaoId);

        lidas.Select(convocacao => convocacao.NumeroDaChamada).Should().Equal(2, 1);
    }

    [Fact]
    public async Task DaInscricao_ConvocacaoOuChamadaExcluida_NaoDevolve()
    {
        Guid inscricaoId = Guid.NewGuid();
        Chamada daConvocacaoExcluida = new ChamadaDeTeste().Construir();
        Chamada excluida = new ChamadaDeTeste().Construir();
        Convocar(daConvocacaoExcluida, inscricaoId, new GrupoDeVagasDeOrigemDeTeste().Construir())
            .MarkAsDeleted("teste", ChamadaDeTeste.Publicacao);
        Convocar(excluida, inscricaoId, new GrupoDeVagasDeOrigemDeTeste().Construir());
        excluida.MarkAsDeleted("teste", ChamadaDeTeste.Publicacao);
        await GravarAsync(daConvocacaoExcluida, excluida);

        IReadOnlyList<ConvocacaoView> lidas = await LerAsync(inscricaoId);

        lidas.Should().BeEmpty();
    }

    private static ConvocacaoView Esperada(Chamada chamada, Convocacao convocacao) => new(
        convocacao.Id,
        chamada.Numero,
        chamada.ProcessoSeletivoId,
        chamada.FaseChave.Valor,
        chamada.VersaoConfiguracaoId,
        new PeriodoDeEnvioView(chamada.PeriodoDeEnvio.Inicio, chamada.PeriodoDeEnvio.Fim),
        new GrupoDeVagasDeOrigemView(
            convocacao.GrupoDeVagasDeOrigem.OfertaCursoOrigemId,
            convocacao.GrupoDeVagasDeOrigem.Modalidade.Codigo,
            convocacao.GrupoDeVagasDeOrigem.Modalidade.Nome));

    private static Convocacao Convocar(Chamada chamada, Guid inscricaoId, GrupoDeVagasDeOrigem grupo) => chamada.Convocar(
        inscricaoId,
        ProtocoloConvocacao.Gerar(Random.Shared.Next(1, int.MaxValue), 1, TimeProvider.System),
        1,
        grupo).Value!;

    private async Task GravarAsync(params Chamada[] chamadas)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        contexto.AddRange(chamadas);
        await contexto.SaveChangesAsync();
    }

    private async Task<IReadOnlyList<ConvocacaoView>> LerAsync(Guid inscricaoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IConvocacaoReader leitor = escopo.ServiceProvider.GetRequiredService<IConvocacaoReader>();

        return await leitor.DaInscricaoAsync(inscricaoId, CancellationToken.None);
    }
}
