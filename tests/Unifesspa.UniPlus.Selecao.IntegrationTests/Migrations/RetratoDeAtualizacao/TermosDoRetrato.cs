namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;

internal static class TermosDoRetrato
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    internal static async Task SemearAsync(UniPlusDbContext banco, JsonElement[] documentos)
    {
        List<TermoConsentimento> existentes = await banco.TermosConsentimento.Include(termo => termo.Versoes).ToListAsync();
        IEnumerable<IGrouping<string, JsonElement>> citacoes = documentos.SelectMany(documento => documento.GetProperty("formularios").EnumerateArray())
            .SelectMany(formulario => formulario.GetProperty("termos").EnumerateArray())
            .GroupBy(termo => termo.GetProperty("termoCodigo").GetString()!, StringComparer.Ordinal);
        foreach (IGrouping<string, JsonElement> grupo in citacoes)
        {
            TermoConsentimento termo = ObterOuCriar(banco, existentes, grupo.Key);
            CriarVersoes(banco, termo, grupo.Max(termo => termo.GetProperty("versaoNumero").GetInt32()));
        }
    }

    private static TermoConsentimento ObterOuCriar(UniPlusDbContext banco, List<TermoConsentimento> existentes, string codigo)
    {
        TermoConsentimento? termo = existentes.Find(termo => termo.Codigo.Valor == codigo);
        if (termo is not null) return termo;
        termo = Exigir(TermoConsentimento.Criar(codigo.Replace('_', ' '), "Texto fictício do termo.", "Base legal fictícia."));
        if (termo.Codigo.Valor != codigo) throw new InvalidOperationException($"Código inválido: {codigo}.");
        banco.TermosConsentimento.Add(termo);
        return termo;
    }

    private static void CriarVersoes(UniPlusDbContext banco, TermoConsentimento termo, int numero)
    {
        while (termo.Versoes.Count < numero)
        {
            Exigir(termo.MarcarRevisado("conta-ficticia-retrato", Instante));
            TermoConsentimentoVersao versao = Exigir(termo.Promover("conta-ficticia-retrato", Instante));
            if (banco.Entry(termo).State != EntityState.Added) banco.Add(versao);
        }
    }

    private static T Exigir<T>(Result<T> resultado) => resultado.IsSuccess
        ? resultado.Value! : throw new InvalidOperationException($"Termo inválido: {string.Join("; ", resultado.Errors.Select(erro => erro.Error.Message))}");

    private static void Exigir(Result resultado)
    {
        if (resultado.IsFailure) throw new InvalidOperationException($"Termo inválido: {string.Join("; ", resultado.Errors.Select(erro => erro.Error.Message))}");
    }
}
