namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;

internal static class CadastrosDaPublicacaoDoRetrato
{
    internal static async Task SemearAsync(UniPlusDbContext banco, JsonElement[] documentos)
    {
        await SemearCalendarioAsync(banco);
        await SemearPesosAsync(banco, documentos);
        await SemearJustificativaAsync(banco);
    }

    private static async Task SemearCalendarioAsync(UniPlusDbContext banco)
    {
        if (await banco.CalendariosDiasUteis.AnyAsync(calendario => calendario.Vigente))
        {
            return;
        }
        CalendarioDiasUteis calendario = Exigir(CalendarioDiasUteis.Criar("Calendário fictício 2026 e 2027",
        new DateOnly(2026, 1, 1), new DateOnly(2027, 12, 31),
        [
            new DiaNaoUtilCriacao("NACIONAL", null, null, null, new DateOnly(2026, 12, 25), "Dia não útil fictício"),
            new DiaNaoUtilCriacao("NACIONAL", null, null, null, new DateOnly(2027, 1, 1), "Dia não útil fictício"),
            new DiaNaoUtilCriacao("NACIONAL", null, null, null, new DateOnly(2027, 12, 25), "Dia não útil fictício"),
        ]));
        Exigir(calendario.MarcarVigente());
        banco.CalendariosDiasUteis.Add(calendario);
    }

    private static async Task SemearPesosAsync(UniPlusDbContext banco, JsonElement[] documentos)
    {
        HashSet<string> existentes = (await banco.PesosAreaEnem.ToListAsync())
            .Select(peso => $"{peso.Resolucao}|{peso.GrupoCurso.Codigo}").ToHashSet(StringComparer.Ordinal);
        foreach (JsonElement classificacao in documentos.Select(documento => documento.GetProperty("classificacao")))
        {
            string resolucao = Texto(classificacao, "resolucaoPesoAreaEnem");
            foreach (JsonElement grupo in classificacao.GetProperty("quadroPesoAreaEnem").EnumerateArray())
            {
                string codigo = Texto(grupo, "grupoAreaEnemCodigo");
                if (existentes.Add($"{PesoAreaEnem.NormalizarResolucao(resolucao)}|{codigo}"))
                    banco.PesosAreaEnem.Add(CriarPeso(resolucao, codigo, grupo));
            }
        }
    }

    private static PesoAreaEnem CriarPeso(string resolucao, string codigo, JsonElement grupo)
    {
        AreaInformada[] areas = [.. grupo.GetProperty("areas").EnumerateArray().Select(area => new AreaInformada(
            Texto(area, "codigo"), area.GetProperty("peso").GetDecimal(),
            area.TryGetProperty("corte", out JsonElement corte) && corte.ValueKind != JsonValueKind.Null ? corte.GetDecimal() : null))];
        return Exigir(PesoAreaEnem.Criar(resolucao, codigo, areas, Texto(grupo, "baseLegal")));
    }

    private static async Task SemearJustificativaAsync(UniPlusDbContext banco)
    {
        const string codigo = "JUSTIFICATIVA_RECURSO_CLASSIFICACAO";
        if (await banco.DadosCandidato.AnyAsync(dado => dado.Codigo == codigo))
        {
            return;
        }
        DadoCandidato dado = Exigir(CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(codigo, "Justificativa do recurso", "Fundamentação fictícia do recurso."),
            new DefinicaoDoDado(TipoDoDado.Texto, QuantidadeDeValores.ValorUnico, null, FormatoTexto.Livre, "RESULTADO_FINAL",
                EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, "Análise do recurso", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)));
        Exigir(dado.SolicitarAprovacaoDaProtecao("solicitante-ficticio", InstanteDoRetrato.Valor.AddDays(-1)));
        Exigir(dado.AprovarProtecao("aprovador-ficticio", InstanteDoRetrato.Valor));
        banco.DadosCandidato.Add(dado);
    }

    private static string Texto(JsonElement elemento, string propriedade) =>
        elemento.GetProperty(propriedade).GetString() ?? throw new InvalidOperationException($"Campo {propriedade} ausente.");

    private static T Exigir<T>(Result<T> resultado) => resultado.IsSuccess
        ? resultado.Value! : throw new InvalidOperationException(string.Join("; ", resultado.Errors.Select(erro => erro.Error.Message)));

    private static void Exigir(Result resultado)
    {
        if (resultado.IsFailure)
        {
            throw new InvalidOperationException(string.Join("; ", resultado.Errors.Select(erro => erro.Error.Message)));
        }
    }
}
