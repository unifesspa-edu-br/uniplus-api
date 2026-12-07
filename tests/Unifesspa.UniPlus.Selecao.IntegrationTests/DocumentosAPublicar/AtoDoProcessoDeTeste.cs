namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class AtoDoProcessoDeTeste
{
    public static NovoAtoDoProcesso Declaracao(Guid processo, Guid principal, Guid? anexo) =>
        new(Guid.CreateVersion7(), processo, "edital", "Edital", null, new DateOnly(2026, 1, 1),
            "Pessoa fictícia", "unidade", "processo", principal, anexo is { } id ? [new AnexoDeclarado(id, "Anexo")] : []);

    public static AtoDoProcesso Criar(Guid processo, Guid principal, Guid? anexo) =>
        AtoDoProcesso.Registrar(Declaracao(processo, principal, anexo), DateTimeOffset.UnixEpoch).Value!;
}
