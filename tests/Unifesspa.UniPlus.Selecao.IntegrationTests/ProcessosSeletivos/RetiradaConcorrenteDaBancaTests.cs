namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;


using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

public sealed class RetiradaConcorrenteDaBancaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task TravarParaRetirada_DesignacaoGravadaDuranteAEspera_RecusaRetirada()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        FaseCronograma fase = processo.CronogramaFases.Single();
        BancaRequerida banca = CenarioDeDesignacaoEmBanca.BancaRequerida(processo);
        await using TransacaoQueRetemBloqueios composicao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await ObterParaAlterarComposicaoEmMontagemAsync(Repositorio(composicao, EsperaMaxima), processo);
        await using TransacaoQueRetemBloqueios retirada = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task espera = Repositorio(retirada, EsperaMaxima).TravarParaRetiradaAsync([banca.Id], default);
        await AguardarBloqueioAsync(fixture.ConnectionString, retirada.Contexto);
        composicao.Contexto.Add(CenarioDeDesignacaoEmBanca.NovaDesignacao(banca.Id));
        await composicao.Contexto.SaveChangesAsync();
        await composicao.ConfirmarAsync();
        await espera.WaitAsync(EsperaMaxima);
        await ConferirRecusaAsync(retirada.Contexto, fase, banca);
    }

    private static async Task ConferirRecusaAsync(UniPlusDbContext contexto, FaseCronograma fase, BancaRequerida banca)
    {
        bool existe = await contexto.Set<DesignacaoNaBanca>().AnyAsync(item => item.BancaId == banca.Id);
        HashSet<Guid> emMontagem = existe ? [banca.Id] : [];
        BancaRetirada retirada = new(LugarDaBanca.Fase, fase.Chave.Valor, banca.Chave, banca.Id, "/bancas");
        ConferenciaDosVinculosDasBancasRetiradas.Conferir([retirada], new HashSet<Guid>(), emMontagem, AtosDasBancas.Nenhum)
            .Should().Contain(item => item.Error.Code == RetificacaoErrorCodes.BancaComDesignacaoNaoSai);
    }



}
