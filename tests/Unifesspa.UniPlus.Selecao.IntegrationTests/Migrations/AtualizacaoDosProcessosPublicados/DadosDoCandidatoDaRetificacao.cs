namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;

internal static class DadosDoCandidatoDaRetificacao
{
    internal static async Task<IReadOnlyList<string>> CadastrarAsync(UniPlusDbContext banco, JsonElement documento, JsonElement fonte)
    {
        List<DadoCandidato> existentes = await banco.DadosCandidato.ToListAsync();
        Dictionary<string, JsonElement> disponiveis = fonte.EnumerateArray().Select(item => item.GetProperty("dado"))
            .ToDictionary(item => Texto(item, "codigo"), StringComparer.Ordinal);
        HashSet<string> necessarios = CodigosCitadosNoDocumento.Ler(documento, "codigoDoDado", "dadoCodigo");
        IncluirDependencias(necessarios, disponiveis, existentes);
        CatalogoDeDados catalogo = new(existentes, await banco.PrecedenciasFase.AsNoTracking().ToListAsync());
        List<string> cadastrados = [];
        foreach (string codigo in necessarios.OrderBy(codigo => EhResumo(disponiveis, codigo)))
            CadastrarSeAusente(banco, codigo, disponiveis, existentes, catalogo, cadastrados);
        await banco.SaveChangesAsync();
        return cadastrados;
    }

    private static void IncluirDependencias(HashSet<string> codigos, Dictionary<string, JsonElement> fonte, List<DadoCandidato> existentes)
    {
        foreach (string codigo in codigos.ToArray())
        {
            if (existentes.Any(dado => dado.Codigo == codigo)) continue;
            if (!fonte.TryGetValue(codigo, out JsonElement dado))
                throw new InvalidDataException($"Dado ausente do catálogo: {codigo}.");
            string binding = Texto(dado.GetProperty("definicao").GetProperty("resolucao"), "binding");
            if (binding.StartsWith("RESUMO_DE_GRUPO:", StringComparison.Ordinal))
                codigos.Add(binding["RESUMO_DE_GRUPO:".Length..]);
        }
    }

    private static bool EhResumo(Dictionary<string, JsonElement> fonte, string codigo) =>
        fonte.TryGetValue(codigo, out JsonElement dado) && Texto(dado.GetProperty("definicao").GetProperty("resolucao"), "binding")
            .StartsWith("RESUMO_DE_GRUPO:", StringComparison.Ordinal);

    private static void CadastrarSeAusente(UniPlusDbContext banco, string codigo, Dictionary<string, JsonElement> fonte,
        List<DadoCandidato> existentes, CatalogoDeDados catalogo, List<string> cadastrados)
    {
        if (existentes.Any(dado => dado.Codigo == codigo)) return;
        if (!fonte.TryGetValue(codigo, out JsonElement entrada)) throw new InvalidDataException($"Dado ausente do catálogo: {codigo}.");
        DadoCandidato criado = Criar(entrada, catalogo);
        AdicionarValores(criado, entrada);
        Exigir(criado.SolicitarAprovacaoDaProtecao("solicitante-ficticio", InstanteDoRetrato.Valor.AddDays(-1)));
        Exigir(criado.AprovarProtecao("aprovador-ficticio", InstanteDoRetrato.Valor));
        banco.DadosCandidato.Add(criado);
        existentes.Add(criado);
        cadastrados.Add(codigo);
    }

    private static DadoCandidato Criar(JsonElement entrada, CatalogoDeDados catalogo)
    {
        JsonElement descritivo = entrada.GetProperty("descritivo");
        JsonElement definicao = entrada.GetProperty("definicao");
        string binding = Texto(definicao.GetProperty("resolucao"), "binding");
        if (!binding.StartsWith("RESUMO_DE_GRUPO:", StringComparison.Ordinal) &&
            binding != $"CAMPO_FORMULARIO:{Texto(entrada, "codigo")}")
            throw new InvalidDataException($"Vínculo de dado não atendido: {Texto(entrada, "codigo")}.");
        DescritivoDoDado descricao = new(Texto(entrada, "codigo"), Texto(descritivo, "nome"), TextoOpcional(descritivo, "descricao"),
            CodigoInformado<ComponenteDeExibicao>.Ler(CodigoOpcional(descritivo, "componenteExibicao")));
        DefinicaoDoDado eixos = LerDefinicao(definicao);
        Result<DadoCandidato> resultado = binding.StartsWith("RESUMO_DE_GRUPO:", StringComparison.Ordinal)
            ? CriacaoDoDado.CriarAgregadoDoAdministrador(descricao, binding["RESUMO_DE_GRUPO:".Length..], catalogo, eixos)
            : CriacaoDoDado.CriarDoAdministrador(descricao, eixos);
        return resultado.IsSuccess ? resultado.Value! : throw new InvalidOperationException(
            $"Dado {descricao.Codigo}: {string.Join("; ", resultado.Errors.Select(erro => erro.Error.Message))}");
    }

    private static DefinicaoDoDado LerDefinicao(JsonElement definicao)
    {
        JsonElement valores = definicao.GetProperty("valores");
        JsonElement protecao = definicao.GetProperty("protecao");
        return new DefinicaoDoDado(
            CodigoInformado<TipoDoDado>.Ler(CodigoOpcional(definicao, "dominio")),
            CodigoInformado<QuantidadeDeValores>.Ler(CodigoOpcional(definicao, "cardinalidade")),
            CodigoInformado<FonteValoresDado>.Ler(CodigoOpcional(valores, "fonte")),
            CodigoInformado<FormatoTexto>.Ler(CodigoOpcional(definicao, "formato")),
            Texto(definicao.GetProperty("resolucao"), "pontoResolucao"),
            CodigoInformado<EscopoDado>.Ler(CodigoOpcional(definicao, "escopo")),
            CodigoInformado<ClassificacaoDeProtecao>.Ler(CodigoOpcional(protecao, "classificacao")),
            Texto(protecao, "finalidade"), CodigoInformado<HipoteseLegalTratamento>.Ler(CodigoOpcional(protecao, "hipoteseLegal")));
    }

    private static void AdicionarValores(DadoCandidato dado, JsonElement entrada)
    {
        foreach (JsonElement valor in entrada.GetProperty("definicao").GetProperty("valores").GetProperty("declarados").EnumerateArray())
            Exigir(dado.AdicionarValorDominio(Texto(valor, "codigo"), TextoOpcional(valor, "descricao"),
                valor.GetProperty("ordem").GetInt32(), valor.GetProperty("ativo").GetBoolean(), TextoOpcional(valor, "orientacao")));
    }

    private static string? CodigoOpcional(JsonElement elemento, string propriedade) =>
        elemento.GetProperty(propriedade).ValueKind == JsonValueKind.Null ? null : Texto(elemento.GetProperty(propriedade), "codigo");

    private static string? TextoOpcional(JsonElement elemento, string propriedade) => elemento.GetProperty(propriedade).GetString();

    private static string Texto(JsonElement elemento, string propriedade) =>
        TextoOpcional(elemento, propriedade) ?? throw new InvalidDataException($"Campo {propriedade} ausente.");

    private static void Exigir(Result resultado)
    {
        if (resultado.IsFailure)
            throw new InvalidOperationException(string.Join("; ", resultado.Errors.Select(erro => erro.Error.Message)));
    }
}
