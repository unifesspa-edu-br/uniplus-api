namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Infrastructure.Persistence;
using Unifesspa.UniPlus.Publicacoes.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class CadastrosComplementaresDoRetrato
{
    internal static async Task SemearAsync(UniPlusDbContext banco, JsonElement[] documentos)
    {
        await SemearUnidadesAsync(banco, documentos);
        await SemearAtosAsync(banco, documentos);
        await SemearMotivosAsync(banco, documentos);
    }

    private static async Task SemearUnidadesAsync(UniPlusDbContext banco, JsonElement[] documentos)
    {
        HashSet<string> existentes = (await banco.Unidades.Select(unidade => unidade.Codigo).ToListAsync()).ToHashSet(StringComparer.Ordinal);
        foreach (JsonElement documento in documentos)
        {
            JsonElement identificacao = documento.GetProperty("identificacao");
            string codigo = Texto(identificacao, "unidadeAdministradoraCodigo");
            if (existentes.Add(codigo))
            {
                banco.Unidades.Add(CriarUnidade(identificacao));
            }
        }
    }

    private static Unidade CriarUnidade(JsonElement identificacao)
    {
        string codigo = Texto(identificacao, "unidadeAdministradoraCodigo");
        return Exigir(Unidade.Criar(Texto(identificacao, "unidadeAdministradoraNome"),
            new($"retrato-{codigo.ToLowerInvariant()}", Texto(identificacao, "unidadeAdministradoraSigla"), codigo, null),
            new(Texto(identificacao, "localidadeCodigoIbge"), Texto(identificacao, "localidadeNome"), Texto(identificacao, "localidadeUf")),
            new(new DateOnly(2020, 1, 1), null), null, TipoUnidade.Centro, true));
    }

    private static async Task SemearAtosAsync(UniPlusDbContext banco, JsonElement[] documentos)
    {
        HashSet<string> existentes = (await banco.Set<TipoAtoPublicado>().Select(ato => ato.Codigo).ToListAsync()).ToHashSet(StringComparer.Ordinal);
        foreach (JsonElement fase in documentos.SelectMany(documento => documento.GetProperty("cronograma").GetProperty("fases").EnumerateArray()))
        {
            foreach (JsonElement ato in fase.GetProperty("publicacoesPrevistas").EnumerateArray())
            {
                string codigo = Texto(ato, "atoCodigo");
                if (existentes.Add(codigo))
                {
                    banco.Add(Exigir(new TipoAtoPublicadoDeTeste { Codigo = codigo, Nome = Texto(ato, "atoNome"), EhResultado = true }.Criar()));
                }
            }
        }
    }

    private static async Task SemearMotivosAsync(UniPlusDbContext banco, JsonElement[] documentos)
    {
        HashSet<string> existentes = (await banco.Set<MotivoDeDecisao>().ToListAsync()).Select(motivo => motivo.Codigo.Valor).ToHashSet(StringComparer.Ordinal);
        foreach (JsonElement motivo in documentos.SelectMany(documento => documento.GetProperty("motivosDeDecisao").EnumerateArray()))
        {
            string codigo = Texto(motivo, "codigo");
            if (existentes.Add(codigo))
            {
                banco.Add(Exigir(MotivoDeDecisao.Criar(new CamposDoMotivo(Texto(motivo, "tipoDeDecisaoCodigo"), codigo,
                    Texto(motivo, "descricao"), null, SentidoDoMotivo.Desfavoravel))));
            }
        }
    }

    private static string Texto(JsonElement elemento, string propriedade) =>
        elemento.GetProperty(propriedade).GetString() ?? throw new InvalidOperationException($"Campo {propriedade} ausente.");

    private static T Exigir<T>(Result<T> resultado) => resultado.IsSuccess
        ? resultado.Value!
        : throw new InvalidOperationException($"Cadastro fictício inválido: {string.Join("; ", resultado.Errors.Select(erro => erro.Error.Message))}");
}
