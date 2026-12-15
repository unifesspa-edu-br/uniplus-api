namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class ApoioDaExigenciaDePublicacao(CascadingFixture fixture)
{
    internal string TipoCodigo { get; } = $"DOC_{Guid.CreateVersion7():N}"[..20].ToUpperInvariant();
    internal async Task<Guid> SemearTipoAprovadoAsync()
    {
        TipoDocumento tipo = TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(TipoCodigo, "Comprovante fictício", null, "IDENTIFICACAO", ["PDF"], 10 * 1024 * 1024,
            ClassificacaoDeProtecao.Pessoal, "Comprovação documental.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        DateTimeOffset instante = new(2026, 11, 2, 9, 0, 0, TimeSpan.Zero);
        tipo.SolicitarAprovacaoDaProtecao("pessoa_ficticia_solicitante", instante).IsSuccess.Should().BeTrue();
        tipo.AprovarProtecao("pessoa_ficticia_aprovadora", instante.AddDays(1)).IsSuccess.Should().BeTrue();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add(tipo);
        await banco.SaveChangesAsync();
        return tipo.Id;
    }

    internal void AcrescentarExigencia(JsonObject documento, bool comRegra)
    {
        JsonObject bloco = documento.ObterOuCriarObjeto("documentosExigidos");
        bloco.ObterOuCriarLista("exigencias").Add(ExigenciaNoPrimeiroFormulario(documento));
        if (comRegra)
        {
            bloco.ObterOuCriarLista("regrasDeComprovacao").Add(new JsonObject { ["forma"] = "DOCUMENTO", ["exigenciaChave"] = "comprovante" });
        }
    }

    private JsonObject ExigenciaNoPrimeiroFormulario(JsonObject documento)
    {
        JsonNode formulario = documento["formularios"]!.AsArray().First()!;
        JsonObject exigencia = JsonNode.Parse($"{{{EscolhasDaExigenciaDeTeste.RequisitosJson}}}")!.AsObject();
        exigencia["basesLegais"] = new JsonArray(new JsonObject { ["referencia"] = "Edital", ["abrangencia"] = "INTERNA_EDITAL", ["situacao"] = "RESOLVIDO" });
        exigencia["chave"] = "comprovante";
        exigencia["tipoDocumentoCodigo"] = TipoCodigo;
        exigencia["faseChave"] = formulario["faseChave"]!.DeepClone();
        exigencia["formularioCodigo"] = formulario["codigo"]!.DeepClone();
        exigencia["aplicabilidade"] = "GERAL";
        exigencia["formatosPermitidos"] = new JsonObject { ["qualquer"] = true };
        exigencia["obrigatorio"] = true;
        return exigencia;
    }
}
