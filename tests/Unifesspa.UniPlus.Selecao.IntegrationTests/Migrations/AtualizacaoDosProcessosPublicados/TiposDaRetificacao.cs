namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;

internal static class TiposDaRetificacao
{
    internal static async Task<IReadOnlyList<string>> CadastrarAsync(UniPlusDbContext banco, JsonElement documento, DocumentosDaRetificacao fontes)
    {
        List<string> gravados = [];
        using JsonDocument documentos = JsonDocument.Parse(fontes.Obter("tipos-documento.json"));
        using JsonDocument bancas = JsonDocument.Parse(fontes.Obter("tipos-banca.json"));
        using JsonDocument fases = JsonDocument.Parse(fontes.Obter("tipos-fase.json"));
        CadastrarDocumentos(banco, documento, documentos.RootElement, gravados);
        CadastrarBancas(banco, documento, bancas.RootElement, gravados);
        CadastrarFases(banco, documento, fases.RootElement, gravados);
        CadastrarEtapas(banco, documento, fontes, gravados);
        await banco.SaveChangesAsync();
        return gravados;
    }

    private static void CadastrarDocumentos(UniPlusDbContext banco, JsonElement documento, JsonElement fonte, List<string> gravados)
    {
        HashSet<string> existentes = banco.TiposDocumento.AsNoTracking().AsEnumerable().Select(x => x.Codigo.Valor).ToHashSet(StringComparer.Ordinal);
        foreach (JsonElement entrada in Ausentes(documento, fonte, "tipoDocumentoCodigo", existentes))
        {
            TipoDocumento tipo = CriarDocumento(entrada);
            Exigir(tipo.SolicitarAprovacaoDaProtecao("solicitante-ficticio", InstanteDoRetrato.Valor.AddDays(-1)));
            Exigir(tipo.AprovarProtecao("aprovador-ficticio", InstanteDoRetrato.Valor));
            banco.TiposDocumento.Add(tipo);
            gravados.Add($"Tipo de documento: {tipo.Codigo.Valor}");
        }
    }

    private static void CadastrarBancas(UniPlusDbContext banco, JsonElement documento, JsonElement fonte, List<string> gravados)
    {
        HashSet<string> existentes = banco.TiposBanca.AsNoTracking().AsEnumerable().Select(x => x.Codigo.Codigo()).ToHashSet(StringComparer.Ordinal);
        foreach (JsonElement entrada in Ausentes(documento, fonte, "tipoBancaCodigo", existentes))
        {
            TipoBanca tipo = CriarBanca(entrada);
            banco.TiposBanca.Add(tipo);
            gravados.Add($"Tipo de banca: {tipo.Codigo.Codigo()}");
        }
    }

    private static void CadastrarFases(UniPlusDbContext banco, JsonElement documento, JsonElement fonte, List<string> gravados)
    {
        HashSet<string> existentes = banco.TiposFase.AsNoTracking().AsEnumerable().Select(x => x.Codigo.Valor).ToHashSet(StringComparer.Ordinal);
        foreach (JsonElement entrada in Ausentes(documento, fonte, "tipoFaseCodigo", existentes))
        {
            TipoFase tipo = CriarFase(entrada);
            banco.TiposFase.Add(tipo);
            gravados.Add($"Tipo de fase: {tipo.Codigo.Valor}");
        }
    }

    private static void CadastrarEtapas(UniPlusDbContext banco, JsonElement documento, DocumentosDaRetificacao fontes, List<string> gravados)
    {
        using JsonDocument fonte = JsonDocument.Parse(fontes.Obter("tipos-etapa.json"));
        HashSet<string> existentes = banco.TiposEtapa.AsNoTracking().Select(x => x.Codigo).ToHashSet(StringComparer.Ordinal);
        foreach (JsonElement entrada in Ausentes(documento, fonte.RootElement, "tipoEtapaCodigo", existentes))
        {
            TipoEtapa tipo = CriarEtapa(banco, entrada);
            banco.TiposEtapa.Add(tipo);
            gravados.Add($"Tipo de etapa: {tipo.Codigo}");
        }
    }

    private static TipoEtapa CriarEtapa(UniPlusDbContext banco, JsonElement entrada)
    {
        JsonElement avaliacao = entrada.GetProperty("avaliacao");
        if (Booleano(avaliacao, "notaDeOrigemNoEnem"))
            throw new InvalidOperationException($"Tipo {Codigo(entrada)}: a fábrica não permite definir a origem da nota no ENEM.");
        TipoEtapa tipo = Valor(TipoEtapa.Criar(Codigo(entrada), Texto(entrada, "nome"), Texto(entrada, "descricao"),
            Booleano(avaliacao, "admitePontuacao"), Booleano(avaliacao, "admiteEliminacao"),
            Booleano(avaliacao, "exigeCorrecaoIndependente"), Booleano(avaliacao, "admiteConferencia")), Codigo(entrada));
        ConceitosPedidos pedidos = ConceitosPedidos.De(avaliacao.GetProperty("conceitosAdmitidos").EnumerateArray().Select(Codigo));
        IReadOnlyList<TipoConceito> conceitos = Valor(pedidos.Resolver(banco.TiposConceito.ToArray()), Codigo(entrada));
        if (TipoEtapa.ViolacoesDaCorrecaoSemConceito(tipo.ExigeCorrecaoIndependente, conceitos).Count > 0)
            throw new InvalidDataException($"Tipo {Codigo(entrada)}: correção independente sem conceito admitido.");
        tipo.SubstituirConceitosAdmitidos(conceitos);
        return tipo;
    }

    private static IEnumerable<JsonElement> Ausentes(JsonElement documento, JsonElement fonte, string propriedade, HashSet<string> existentes)
    {
        Dictionary<string, JsonElement> disponiveis = fonte.EnumerateArray().ToDictionary(Codigo, StringComparer.Ordinal);
        foreach (string codigo in CodigosCitadosNoDocumento.Ler(documento, propriedade).Order(StringComparer.Ordinal))
        {
            if (existentes.Contains(codigo)) continue;
            if (!disponiveis.TryGetValue(codigo, out JsonElement entrada))
                throw new InvalidDataException($"Tipo ausente do catálogo: {codigo}.");
            yield return entrada;
        }
    }

    private static TipoDocumento CriarDocumento(JsonElement entrada)
    {
        DeclaracaoDoTipoDocumento declaracao = new(Codigo(entrada), Texto(entrada, "nome"), Texto(entrada, "descricao"),
            Texto(entrada, "categoria"), entrada.GetProperty("formatosAceitos").EnumerateArray().Select(x => x.GetString()!).ToArray(),
            entrada.GetProperty("tamanhoMaximoBytes").GetInt64(),
            CodigoInformado<ClassificacaoDeProtecao>.Ler(Codigo(entrada.GetProperty("classificacaoProtecao"))),
            Texto(entrada, "finalidadeTratamento"), CodigoInformado<HipoteseLegalTratamento>.Ler(Codigo(entrada.GetProperty("hipoteseLegal"))));
        return Valor(TipoDocumento.Criar(declaracao), Codigo(entrada));
    }

    private static TipoBanca CriarBanca(JsonElement entrada)
    {
        DeclaracaoDoTipoDeBanca declaracao = new(Texto(entrada, "nome"), Texto(entrada, "faseTipica"), Texto(entrada, "descricao"),
            Codigo(entrada.GetProperty("papel")), Booleano(entrada, "exigeDuasOuMaisBancas"),
            Booleano(entrada, "encerraRecursoNaPrimeiraInstancia"),
            entrada.GetProperty("tiposDeDecisaoJulgados").EnumerateArray().Select(Codigo).ToArray());
        return Valor(TipoBanca.Criar(Codigo(entrada), declaracao), Codigo(entrada));
    }

    private static TipoFase CriarFase(JsonElement entrada)
    {
        SinalizadoresInformados sinalizadores = new(Booleano(entrada, "agrupaEtapas"), Booleano(entrada, "permitePedidoDeReenvio"),
            Booleano(entrada, "coletaInscricao"), Booleano(entrada, "coletaSolicitacaoIsencao"), Booleano(entrada, "organizadaEmChamadas"));
        return Valor(TipoFase.Criar(Codigo(entrada), Texto(entrada, "nome"), Texto(entrada, "descricao"),
            Texto(entrada, "baseLegal"), Codigo(entrada.GetProperty("origemData")), sinalizadores), Codigo(entrada));
    }

    private static string Codigo(JsonElement entrada)
    {
        JsonElement codigo = entrada.GetProperty("codigo");
        return (codigo.ValueKind == JsonValueKind.Object ? codigo.GetProperty("codigo") : codigo).GetString()
            ?? throw new InvalidDataException("Código ausente do catálogo.");
    }

    private static string? Texto(JsonElement entrada, string propriedade) => entrada.GetProperty(propriedade).GetString();

    private static bool Booleano(JsonElement entrada, string propriedade) => entrada.GetProperty(propriedade).GetBoolean();

    private static T Valor<T>(Result<T> resultado, string codigo) => resultado.IsSuccess ? resultado.Value! :
        throw new InvalidOperationException($"Tipo {codigo}: {string.Join("; ", resultado.Errors.Select(erro => erro.Error.Message))}");

    private static void Exigir(Result resultado)
    {
        if (resultado.IsFailure)
            throw new InvalidOperationException(string.Join("; ", resultado.Errors.Select(erro => erro.Error.Message)));
    }
}
