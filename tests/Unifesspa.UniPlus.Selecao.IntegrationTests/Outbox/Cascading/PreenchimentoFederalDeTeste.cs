namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;

internal static class PreenchimentoFederalDeTeste
{
    internal static void DeclararConformeDistribuicao(ProcessoSeletivo processo)
    {
        if (processo.Preenchimento is not null || processo.DistribuicaoVagas.Count == 0) return;
        if (processo.DistribuicaoVagas.All(oferta => oferta.RegraDistribuicao.Codigo == RegraDeDistribuicaoDeVagas.Lei12711.Codigo()))
            processo.DefinirPreenchimentoDasVagas(Criar()).IsSuccess.Should().BeTrue();
        else
            DeclararParaOfertasInstitucionais(processo);
    }

    internal static PreenchimentoDeclarado Criar()
    {
        RegraDoCatalogoCitada ocupacao = Regra(RegraDeOcupacaoDasVagas.Lei12711.Codigo());
        RegraDoCatalogoCitada quadro = Regra(RegraDoQuadroDeRemanejamento.Lei12711.Codigo());
        string?[] ordem = ocupacao.DeclaracaoDaRegra.GetProperty("ordem_de_ocupacao").EnumerateArray().Select(item => item.GetString()).ToArray();
        LinhaDeclarada?[] linhas = quadro.DeclaracaoDaRegra.GetProperty("quadro_de_remanejamento").EnumerateArray().Select(Linha).ToArray();
        return new(new(ocupacao), new(quadro), null, ordem, linhas);
    }

    internal static void DeclararParaOfertaInstitucionalAmpla(ProcessoSeletivo processo)
    {
        if (processo.Preenchimento is not null || processo.DistribuicaoVagas.Count == 0) return;
        if (!processo.DistribuicaoVagas.All(oferta => oferta.RegraDistribuicao.Codigo == RegraDeDistribuicaoDeVagas.Institucional.Codigo()
            && oferta.Modalidades.Count == 1 && oferta.Modalidades.Single().Codigo == "AC")) return;
        processo.DefinirPreenchimentoDasVagas(CriarParaAmpla()).IsSuccess.Should().BeTrue();
    }

    internal static void DeclararParaOfertasInstitucionais(ProcessoSeletivo processo)
    {
        if (processo.Preenchimento is not null || processo.DistribuicaoVagas.Count == 0) return;
        if (!processo.DistribuicaoVagas.All(oferta => oferta.RegraDistribuicao.Codigo == RegraDeDistribuicaoDeVagas.Institucional.Codigo())) return;
        processo.DefinirPreenchimentoDasVagas(CriarParaOfertas(processo)).IsSuccess.Should().BeTrue();
    }

    internal static PreenchimentoDeclarado CriarParaOfertas(ProcessoSeletivo processo)
    {
        ModalidadeSelecionada[] modalidades = [.. processo.DistribuicaoVagas.SelectMany(oferta => oferta.Modalidades).DistinctBy(modalidade => modalidade.Codigo)];
        RegraDoCatalogoCitada ocupacao = Regra(RegraDeOcupacaoDasVagas.NaOrdemDeclarada.Codigo());
        RegraDoCatalogoCitada quadro = Regra(RegraDoQuadroDeRemanejamento.DoCadastroDasModalidades.Codigo());
        string?[] ordem = [.. modalidades.Select(modalidade => modalidade.Codigo)];
        LinhaDeclarada?[] linhas = [.. modalidades.Select(modalidade => new LinhaDeclarada(modalidade.Codigo, LinhaDoCadastroDaModalidade.Destinos(modalidade).ToArray()))];
        return new(new(ocupacao), new(quadro), null, ordem, linhas);
    }

    internal static PreenchimentoDeclarado CriarParaAmpla()
    {
        RegraDoCatalogoCitada ocupacao = Regra(RegraDeOcupacaoDasVagas.NaOrdemDeclarada.Codigo());
        RegraDoCatalogoCitada quadro = Regra(RegraDoQuadroDeRemanejamento.DoCadastroDasModalidades.Codigo());
        return new(new(ocupacao), new(quadro), null, ["AC"], [new LinhaDeclarada("AC", [])]);
    }

    private static LinhaDeclarada Linha(JsonElement item) => new(item.GetProperty("modalidade").GetString(),
        item.TryGetProperty("destinos", out JsonElement destinos) ? destinos.EnumerateArray().Select(destino => destino.GetString()).ToArray() : null);

    internal static RegraDoCatalogoCitada Regra(string codigo, string versao = "v1")
    {
        RegraCatalogoSeedItem item = RegraCatalogoSeed.Itens.Single(regra => regra.Codigo == codigo && regra.Versao == versao);
        RegraCatalogo regra = RegraCatalogo.Criar(item.Codigo, item.Versao, item.Tipo, JsonSerializer.Deserialize<JsonElement>(item.DeclaracaoDaRegraJson),
            JsonSerializer.Deserialize<JsonElement>(item.InvariantesJson), item.BaseLegal);
        return RegraDoCatalogoCitada.De(regra);
    }
}
