namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.ValueObjects;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Infrastructure.Persistence;

internal static class CadastrosDoRetrato
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

    internal static async Task SemearAsync(IServiceProvider servicos)
    {
        string pasta = Environment.GetEnvironmentVariable("UNIPLUS_JSON_DOS_PROCESSOS")
            ?? throw new InvalidOperationException("Informe UNIPLUS_JSON_DOS_PROCESSOS.");
        using JsonDocument psr = await LerAsync(pasta, "psr-2027.configuracao.json");
        using JsonDocument medicina = await LerAsync(pasta, "medicina-2027.configuracao.json");
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await SemearDocumentosAsync(banco, [psr.RootElement, medicina.RootElement]);
        await banco.SaveChangesAsync();
    }

    private static async Task<JsonDocument> LerAsync(string pasta, string arquivo)
    {
        await using FileStream fluxo = File.OpenRead(CaminhoDoArquivoDoRetrato.Em(pasta, arquivo));
        return await JsonDocument.ParseAsync(fluxo);
    }

    private static async Task SemearDocumentosAsync(UniPlusDbContext banco, JsonElement[] documentos)
    {
        JsonElement[] ofertas = [.. documentos.SelectMany(documento => documento.GetProperty("distribuicaoVagas").EnumerateArray())];
        JsonElement fada = documentos[0].GetProperty("fada");
        Dictionary<string, JsonElement> cidades = fada.GetProperty("municipios").EnumerateArray()
            .ToDictionary(municipio => Texto(municipio, "nome"), StringComparer.Ordinal);
        await CadastrosComplementaresDoRetrato.SemearAsync(banco, documentos);
        await TermosDoRetrato.SemearAsync(banco, documentos);
        await CadastrosDaPublicacaoDoRetrato.SemearAsync(banco, documentos);
        string grupo = Texto(documentos[0].GetProperty("classificacao").GetProperty("quadroPesoAreaEnem")[0], "grupoAreaEnemCodigo");
        await SemearOfertasAsync(banco, ofertas, cidades, grupo);
        await SemearReferenciaAsync(banco, ofertas);
        await SemearAtendimentoAsync(banco, documentos);
        await SemearBaseLegalAsync(banco, fada);
        await ConferirModalidadesAsync(banco, ofertas);
    }

    private static async Task SemearOfertasAsync(UniPlusDbContext banco, JsonElement[] ofertas, Dictionary<string, JsonElement> cidades, string grupo)
    {
        HashSet<string> existentes = (await banco.OfertasCurso.Select(oferta => oferta.Codigo).ToListAsync()).ToHashSet(StringComparer.Ordinal);
        Dictionary<string, Unidade> unidades = new(StringComparer.Ordinal);
        foreach (JsonElement oferta in ofertas.DistinctBy(oferta => Texto(oferta, "ofertaCursoCodigo"))
                     .Where(oferta => !existentes.Contains(Texto(oferta, "ofertaCursoCodigo"))))
        {
            AdicionarOferta(banco, oferta, cidades[Texto(oferta, "cidadeDoLocalDeOferta")], unidades, grupo);
        }
    }

    private static void AdicionarOferta(UniPlusDbContext banco, JsonElement dados, JsonElement cidade, Dictionary<string, Unidade> unidades, string grupo)
    {
        string codigo = Texto(dados, "ofertaCursoCodigo");
        Unidade unidade = ObterUnidade(banco, dados, cidade, unidades);
        Curso curso = Exigir(Curso.Criar(codigo, Texto(dados, "cursoNome"), Texto(dados, "cursoGrau"), "Graduação", grupo));
        LocalOferta local = Exigir(LocalOferta.Criar(new("CAMPUS_SEDE", null, Texto(cidade, "codigoIbge"), Texto(cidade, "nome"), Texto(cidade, "uf"), null, null), Instante));
        UnidadeOfertante copia = Exigir(UnidadeOfertante.Criar(unidade.Id, unidade.Sigla, Texto(dados, "unidadeOfertanteNome"), nameof(TipoUnidade.Instituto)));
        string?[] turnos = [.. dados.GetProperty("turnos").EnumerateArray().Select(turno => turno.GetString())];
        OfertaCurso oferta = Exigir(OfertaCurso.Criar(curso.Id, local.Id, copia,
            new(codigo, "REGULAR", null, "EXTENSIVO", Texto(dados, "regimeDeTurno"), turnos)));
        banco.AddRange(curso, local, oferta);
    }

    private static Unidade ObterUnidade(UniPlusDbContext banco, JsonElement oferta, JsonElement cidade, Dictionary<string, Unidade> unidades)
    {
        string nome = Texto(oferta, "unidadeOfertanteNome");
        if (unidades.TryGetValue(nome, out Unidade? existente))
        {
            return existente;
        }
        string codigo = $"RETRATO{unidades.Count + 1}";
        Unidade unidade = Exigir(Unidade.Criar(nome, new($"retrato-{unidades.Count + 1}", codigo, codigo, null),
            new(Texto(cidade, "codigoIbge"), Texto(cidade, "nome"), Texto(cidade, "uf")),
            new(new DateOnly(2020, 1, 1), null), null, TipoUnidade.Instituto, true));
        unidades.Add(nome, unidade);
        banco.Unidades.Add(unidade);
        return unidade;
    }

    private static async Task SemearReferenciaAsync(UniPlusDbContext banco, JsonElement[] ofertas)
    {
        string[] censos = [.. ofertas.Select(oferta => Texto(oferta, "referenciaDemograficaCodigo")).Distinct(StringComparer.Ordinal)];
        HashSet<string> existentes = (await banco.ReferenciasReservaDemografica.Select(referencia => referencia.CensoReferencia).ToListAsync()).ToHashSet(StringComparer.Ordinal);
        foreach (string censo in censos.Where(item => !existentes.Contains(item)))
        {
            banco.ReferenciasReservaDemografica.Add(Exigir(ReferenciaReservaDemografica.Criar(censo, 50m, 1m, 5m, "Base legal fictícia")));
        }
    }

    private static async Task SemearAtendimentoAsync(UniPlusDbContext banco, JsonElement[] documentos)
    {
        HashSet<string> condicoes = (await banco.CondicoesAtendimento.ToListAsync()).Select(item => item.Codigo.Valor).ToHashSet(StringComparer.Ordinal);
        HashSet<string> deficiencias = (await banco.TiposDeficiencia.ToListAsync()).Select(turno => turno.Codigo.Valor).ToHashSet(StringComparer.Ordinal);
        foreach (JsonElement atendimento in documentos.Select(documento => documento.GetProperty("atendimento")))
        {
            AdicionarCondicoes(banco, atendimento, condicoes);
            AdicionarDeficiencias(banco, atendimento, deficiencias);
        }
    }

    private static void AdicionarCondicoes(UniPlusDbContext banco, JsonElement atendimento, HashSet<string> existentes)
    {
        foreach (JsonElement item in atendimento.GetProperty("condicoes").EnumerateArray())
        {
            string codigo = Texto(item, "condicaoCodigo");
            if (existentes.Add(codigo))
            {
                banco.CondicoesAtendimento.Add(Exigir(CondicaoAtendimentoEspecializado.Criar(codigo, Texto(item, "condicaoNome"), null)));
            }
        }
    }

    private static void AdicionarDeficiencias(UniPlusDbContext banco, JsonElement atendimento, HashSet<string> existentes)
    {
        foreach (JsonElement item in atendimento.GetProperty("tiposDeficiencia").EnumerateArray())
        {
            string codigo = Texto(item, "tipoDeficienciaCodigo");
            if (existentes.Add(codigo))
            {
                banco.TiposDeficiencia.Add(Exigir(TipoDeficiencia.Criar(codigo, Texto(item, "tipoDeficienciaNome"), "Descrição fictícia")));
            }
        }
    }

    private static async Task SemearBaseLegalAsync(UniPlusDbContext banco, JsonElement fada)
    {
        string codigo = Texto(fada, "baseLegalCodigo");
        if ((await banco.BasesLegaisDoFada.ToListAsync()).Any(baseLegal => baseLegal.Codigo.Valor == codigo))
        {
            return;
        }
        IEnumerable<(string? CodigoIbge, string? Nome, string? Uf)> municipios = fada.GetProperty("municipios").EnumerateArray()
            .Select(municipio => ((string?)Texto(municipio, "codigoIbge"), (string?)Texto(municipio, "nome"), (string?)Texto(municipio, "uf")));
        BaseLegalDoFada baseLegal = Exigir(BaseLegalDoFada.Criar(Texto(fada, "tipoInstrumento"), Texto(fada, "identificacao"), Texto(fada, "descricao"), municipios));
        if (baseLegal.Codigo.Valor != codigo)
        {
            throw new InvalidOperationException($"Código da base legal divergente: {codigo}.");
        }
        banco.BasesLegaisDoFada.Add(baseLegal);
    }

    private static async Task ConferirModalidadesAsync(UniPlusDbContext banco, JsonElement[] ofertas)
    {
        HashSet<string> existentes = (await banco.Modalidades.ToListAsync()).Select(municipio => municipio.Codigo.Valor).ToHashSet(StringComparer.Ordinal);
        string[] faltantes = [.. ofertas.SelectMany(oferta => oferta.GetProperty("modalidades").EnumerateArray())
            .Select(municipio => Texto(municipio, "codigo")).Distinct(StringComparer.Ordinal).Where(item => !existentes.Contains(item))];
        if (faltantes.Length > 0)
        {
            throw new InvalidOperationException($"Modalidades ausentes da semente: {string.Join(", ", faltantes)}.");
        }
    }

    private static string Texto(JsonElement elemento, string propriedade) =>
        elemento.GetProperty(propriedade).GetString() ?? throw new InvalidOperationException($"Campo {propriedade} ausente.");

    private static T Exigir<T>(Result<T> resultado) => resultado.IsSuccess
        ? resultado.Value!
        : throw new InvalidOperationException($"Cadastro fictício inválido: {string.Join("; ", resultado.Errors.Select(erro => erro.Error.Message))}");
}
