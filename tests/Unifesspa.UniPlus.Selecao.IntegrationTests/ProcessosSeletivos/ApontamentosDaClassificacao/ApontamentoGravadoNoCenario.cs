namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApontamentosDaClassificacao;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

internal static class ApontamentoGravadoNoCenario
{
    /// <summary>A pessoa no curso em que o cálculo do cenário a classifica.</summary>
    internal static PessoaNoCurso NoCurso(CalculoDaClassificacao calculo, Guid inscricao) =>
        new(inscricao, calculo.Ofertas.Single().OfertaCursoOrigemId);

    /// <summary>Grava um apontamento direto no banco.</summary>
    internal static async Task<ErroApontadoNoCalculo> ApontarAsync(
        this CenarioDoParecerSobreOCalculo cenario, CalculoDaClassificacao calculo, PessoaNoCurso? pessoa, DateTimeOffset instante)
    {
        ErroApontadoNoCalculo apontamento = ErroApontadoNoCalculo.Registrar(calculo, cenario.BancaId, pessoa,
            TextoSensivelCifrado.Reidratar([1, 2, 3]), new("conta-ficticia", "Avaliadora de Teste", instante));
        new ApontamentosDeErroRepository(cenario.Contexto).Adicionar(apontamento);
        await cenario.Contexto.SaveChangesAsync();
        cenario.Contexto.ChangeTracker.Clear();
        return apontamento;
    }
}
