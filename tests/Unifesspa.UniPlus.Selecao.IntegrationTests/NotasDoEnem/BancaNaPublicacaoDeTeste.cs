namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using ProcessosSeletivos.PareceresDaClassificacao;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

/// <summary>Os pareceres da banca sobre o cálculo, gravados direto no banco em nome de uma banca do processo.</summary>
internal static class BancaNaPublicacaoDeTeste
{
    private static AutoriaDoRegistro Autoria => new("conta-ficticia", "Avaliadora de Teste", DateTimeOffset.UtcNow);

    /// <summary>Calcula o preliminar pela rota e dá parecer sobre todas as inscrições dele.</summary>
    /// <returns>O cálculo.</returns>
    internal static async Task<Guid> CalcularComPareceresAsync(
        this ApoioDoCalculoPelaRota apoio, WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario)
    {
        JsonElement calculo = await CorpoAsync(await PedirAsync(host, cenario), HttpStatusCode.Created);
        Guid calculoId = calculo.GetProperty("id").GetGuid();
        await apoio.DarPareceresAsync(cenario, calculoId);
        return calculoId;
    }

    /// <summary>Dá parecer sobre todas as inscrições do cálculo; o de quem já tinha parecer substitui o anterior.</summary>
    internal static Task DarPareceresAsync(this ApoioDoCalculoPelaRota apoio, Cenario cenario, Guid calculoId) =>
        apoio.NoBancoAsync(async db =>
        {
            Guid[] inscricoes = [.. cenario.Inscricoes.Values];
            CalculoDaClassificacao calculo = (await new LeitorDoCalculoDasInscricoes(db).LerAsync(cenario.Processo.ProcessoId, calculoId, inscricoes))!;
            Guid banca = await BancaAsync(db, cenario);
            PareceresDaClassificacaoRepository pareceres = new(db);
            IReadOnlyDictionary<Guid, ParecerVigenteDaClassificacao> anteriores = await pareceres.ObterVigentesAsync(calculo.OcorrenciaDoItem(), inscricoes);
            foreach (SituacaoDaPessoaNoCalculo pessoa in SituacaoDaPessoaNoCalculo.DasPessoas(calculo, inscricoes))
                pareceres.Adicionar(ParecerDaClassificacao.Registrar(calculo, pessoa, banca,
                    new(await MotivoDoParecerDeTeste.GravarAsync(db, pessoa.Sentido), ItensDoEditalDescumpridos.Criar(null, "itensDescumpridos").Value!, null), Autoria,
                    anteriores.GetValueOrDefault(pessoa.InscricaoId)?.Parecer.Id));
            return await db.SaveChangesAsync();
        });

    private static Task<Guid> BancaAsync(UniPlusDbContext db, Cenario cenario) => db.Set<IdentidadeDaBanca>().AsNoTracking()
        .Where(banca => banca.ProcessoSeletivoId == cenario.Processo.ProcessoId).Select(static banca => banca.Id).FirstAsync();
}
