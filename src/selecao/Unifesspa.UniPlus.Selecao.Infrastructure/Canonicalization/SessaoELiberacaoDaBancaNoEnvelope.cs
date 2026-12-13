namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A forma da sessão e o instante de liberação da declaração de participação da banca, em quatro chaves próprias; a banca que não
/// as declara leva null em todas. O rótulo da forma fica congelado ao lado do código.
/// </summary>
internal static class SessaoELiberacaoDaBancaNoEnvelope
{
    internal static readonly string[] Chaves =
        ["formaDaSessao", "localDaSessao", "enderecoInstitucionalDaSessao", "dataDeLiberacaoDaDeclaracao"];

    internal static void Escrever(JsonObject banca, string? forma, string? local, string? endereco, DateTimeOffset? liberacao)
    {
        banca["formaDaSessao"] = forma;
        banca["localDaSessao"] = local;
        banca["enderecoInstitucionalDaSessao"] = endereco;
        banca["dataDeLiberacaoDaDeclaracao"] = liberacao is { } data ? HashCanonicalComputer.SerializeInstantCanonical(data) : null;
        if (CatalogoDe<FormaDaSessao>.TentarObter(forma, out FormaDaSessao conhecida))
        {
            ContextoDosRotulos.Acrescentar(banca, "formaDaSessao", conhecida);
        }
    }

    internal static SessaoELiberacaoDaBanca Ler(LeitorEnvelope leitor, JsonObject item, string path)
    {
        string? forma = leitor.TextoOpcional(item, "formaDaSessao", path);
        string? local = leitor.TextoOpcional(item, "localDaSessao", path);
        string? endereco = leitor.TextoOpcional(item, "enderecoInstitucionalDaSessao", path);
        DateTimeOffset? data = leitor.InstanteOpcional(item, "dataDeLiberacaoDaDeclaracao", path);
        SessaoDeclarada? sessao = forma is null && local is null && endereco is null ? null : new(forma, local, endereco);

        return leitor.Falhou ? new(null, null) : Conferir(leitor, sessao, data, path);
    }

    private static SessaoELiberacaoDaBanca Conferir(LeitorEnvelope leitor, SessaoDeclarada? sessao, DateTimeOffset? data, string path)
    {
        Result<SessaoELiberacaoDaBanca> conferidas = SessaoELiberacaoDaBanca.Criar(sessao, data is null ? null : new LiberacaoDeclarada(data), path);

        return conferidas.IsFailure ? leitor.Propagar<SessaoELiberacaoDaBanca>(conferidas.Errors, path) : conferidas.Value!;
    }
}
