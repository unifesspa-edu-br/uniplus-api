namespace Unifesspa.UniPlus.Ingresso.IntegrationTests.Convocacoes;

using AwesomeAssertions;

using Infrastructure;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(IngressoComPostgres.Name)]
public sealed class LeituraDasConvocacoesTests(MonolitoPostgresFixture fixture)
{
    [Fact]
    public async Task DasInscricoes_ComDuasConvocacoesEUmaInscricaoSemConvocacao_DevolveAsConvocacoesPedidas()
    {
        Guid inscricao = Guid.NewGuid();
        Chamada primeira = new ChamadaDeTeste().Construir();
        Chamada segunda = new ChamadaDeTeste { Numero = 2 }.Construir();
        Convocacao naPrimeira = Convocar(primeira, inscricao, new GrupoDeVagasDeOrigemDeTeste().Construir());
        Convocacao naSegunda = Convocar(segunda, inscricao, new GrupoDeVagasDeOrigemDeTeste().Construir());
        Convocar(primeira, Guid.NewGuid(), new GrupoDeVagasDeOrigemDeTeste().Construir());
        await GravarAsync(primeira, segunda);

        IReadOnlyList<ConvocacaoView> lidas = await LerAsync(leitor => leitor.DasInscricoesAsync([inscricao, Guid.NewGuid()], CancellationToken.None));

        lidas.Should().Equal(Esperada(primeira, naPrimeira), Esperada(segunda, naSegunda));
    }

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

        IReadOnlyList<ConvocacaoView> lidas = await LerAsync(leitor => leitor.DaInscricaoAsync(inscricaoId, CancellationToken.None));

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

        IReadOnlyList<ConvocacaoView> lidas = await LerAsync(leitor => leitor.DaInscricaoAsync(inscricaoId, CancellationToken.None));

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

        IReadOnlyList<ConvocacaoView> lidas = await LerAsync(leitor => leitor.DaInscricaoAsync(inscricaoId, CancellationToken.None));

        lidas.Should().BeEmpty();
    }

    [Fact]
    public async Task DaChamada_DevolveOsConvocadosNaoExcluidosDelaENenhumDeOutraDoMesmoProcesso()
    {
        Chamada lida = new ChamadaDeTeste().Construir();
        Chamada outra = new ChamadaDeTeste { ProcessoSeletivoId = lida.ProcessoSeletivoId, Numero = 2 }.Construir();
        Convocacao primeira = Convocar(lida, Guid.NewGuid(), new GrupoDeVagasDeOrigemDeTeste().Construir());
        Convocacao segunda = Convocar(lida, Guid.NewGuid(), new GrupoDeVagasDeOrigemDeTeste { ModalidadeCodigo = "OUTRA" }.Construir());
        Convocar(lida, Guid.NewGuid(), new GrupoDeVagasDeOrigemDeTeste().Construir()).MarkAsDeleted("teste", ChamadaDeTeste.Publicacao);
        Convocar(outra, primeira.InscricaoId, new GrupoDeVagasDeOrigemDeTeste().Construir());
        await GravarAsync(lida, outra);

        IReadOnlyList<ConvocacaoView> lidas = await LerAsync(leitor => leitor.DaChamadaAsync(lida.Id, CancellationToken.None));

        lidas.Should().BeEquivalentTo([Esperada(lida, primeira), Esperada(lida, segunda)]);
    }

    [Fact]
    public async Task DaChamada_InexistenteExcluidaOuSoComConvocacaoExcluida_NaoDevolve()
    {
        Chamada excluida = new ChamadaDeTeste().Construir();
        Convocar(excluida, Guid.NewGuid(), new GrupoDeVagasDeOrigemDeTeste().Construir());
        excluida.MarkAsDeleted("teste", ChamadaDeTeste.Publicacao);
        Chamada comConvocacaoExcluida = new ChamadaDeTeste().Construir();
        Convocar(comConvocacaoExcluida, Guid.NewGuid(), new GrupoDeVagasDeOrigemDeTeste().Construir())
            .MarkAsDeleted("teste", ChamadaDeTeste.Publicacao);
        await GravarAsync(excluida, comConvocacaoExcluida);

        (await LerAsync(leitor => leitor.DaChamadaAsync(Guid.NewGuid(), CancellationToken.None))).Should().BeEmpty();
        (await LerAsync(leitor => leitor.DaChamadaAsync(excluida.Id, CancellationToken.None))).Should().BeEmpty();
        (await LerAsync(leitor => leitor.DaChamadaAsync(comConvocacaoExcluida.Id, CancellationToken.None))).Should().BeEmpty();
    }

    [Fact]
    public async Task OfertasDeCurso_DevolveADeCadaConvocacaoPedida()
    {
        Guid inscricaoId = Guid.NewGuid();
        Chamada chamada = new ChamadaDeTeste().Construir();
        Convocacao pedida = Convocar(chamada, inscricaoId, new GrupoDeVagasDeOrigemDeTeste().Construir());
        Convocar(chamada, Guid.NewGuid(), new GrupoDeVagasDeOrigemDeTeste().Construir());
        Convocacao excluida = Convocar(chamada, Guid.NewGuid(), new GrupoDeVagasDeOrigemDeTeste().Construir());
        excluida.MarkAsDeleted("teste", ChamadaDeTeste.Publicacao);
        await GravarAsync(chamada);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();

        IReadOnlyDictionary<Guid, Guid> ofertas = await escopo.ServiceProvider.GetRequiredService<IConvocacaoReader>()
            .OfertasDeCursoAsync([pedida.Id, excluida.Id, Guid.NewGuid()], CancellationToken.None);

        ofertas.Should().BeEquivalentTo(new Dictionary<Guid, Guid> { [pedida.Id] = pedida.GrupoDeVagasDeOrigem.OfertaCursoOrigemId });
    }

    private static ConvocacaoView Esperada(Chamada chamada, Convocacao convocacao) => new(
        convocacao.Id,
        chamada.Id,
        convocacao.InscricaoId,
        chamada.Numero,
        chamada.ProcessoSeletivoId,
        chamada.FaseChave.Valor,
        chamada.VersaoConfiguracaoId,
        new PeriodoDeEnvioView(chamada.PeriodoDeEnvio.Inicio, chamada.PeriodoDeEnvio.Fim),
        new GrupoDeVagasDeOrigemView(
            convocacao.GrupoDeVagasDeOrigem.OfertaCursoOrigemId,
            convocacao.GrupoDeVagasDeOrigem.Modalidade.Codigo,
            convocacao.GrupoDeVagasDeOrigem.Modalidade.Nome));

    private static Convocacao Convocar(Chamada chamada, Guid inscricaoId, GrupoDeVagasDeOrigem grupo) => chamada.Convocar(inscricaoId, 1, grupo, TipoDaConvocacao.Vaga);

    private async Task GravarAsync(params Chamada[] chamadas)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        contexto.AddRange(chamadas);
        await contexto.SaveChangesAsync();
    }

    private async Task<IReadOnlyList<ConvocacaoView>> LerAsync(Func<IConvocacaoReader, Task<IReadOnlyList<ConvocacaoView>>> consulta)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();

        return await consulta(escopo.ServiceProvider.GetRequiredService<IConvocacaoReader>());
    }
}
