namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cascata;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ApoioDoPreenchimentoDasVagas
{
    internal static ConfiguracaoDistribuicaoVagas Oferta() => ApoioDasModalidadesOfertadas.Oferta(
        [ApoioDasModalidadesOfertadas.Ampla(), ApoioDasModalidadesOfertadas.AcaoAfirmativa("PCD", PredicadoDnf.SemClausula)], OfertaCursoDeTeste.Medicina);

    internal static ModalidadeSelecionada Cruzada(string codigo, string par, string? fallback) =>
        ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.AcaoAfirmativa, ComposicaoVagasModalidade.SuplementarAoTotal) with { RegraRemanejamento = RegraRemanejamentoModalidade.Cruzado, RemanejamentoPar = par, RemanejamentoFallback = fallback, BaseLegal = "base legal" }, 10).Value!;

    internal static ConfiguracaoDistribuicaoVagas OfertaFederal(ModalidadeSelecionada[] modalidades) =>
        ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(), new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = 10 * modalidades.Length,
            PercentualDaReservaLegal = 0.5m,
            ReferenciaDemografica = DistribuicaoDeVagasDeTeste.Demografica(),
            RegraDeAjuste = DistribuicaoDeVagasDeTeste.Regra("AJUSTE_VAGAS_ARTIGO_11_PARAGRAFO_UNICO"),
            RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Lei12711.Codigo(), "v1", new string('a', 64)),
            Modalidades = modalidades,
        }, new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;

    internal static ModalidadeSelecionada ModalidadeDoConjunto(string codigo) => codigo switch
    {
        "AC" => ApoioDasModalidadesOfertadas.Ampla(),
        "AC_I" => Cruzada("AC_I", "AC_Q", null),
        "AC_Q" => Cruzada("AC_Q", "AC_I", null),
        "AC_PCD" => ApoioDasModalidadesOfertadas.AcaoAfirmativa(codigo, PredicadoDnf.SemClausula),
        _ => ApoioDasModalidadesOfertadas.CotaDaLei(codigo, PredicadoDnf.SemClausula),
    };

    internal static RegraCatalogo RegraDaSemente(TipoRegra tipo, int indice)
    {
        RegraCatalogoSeedItem item = RegraCatalogoSeed.Itens.Where(regra => regra.Tipo == tipo).ElementAt(indice);
        return RegraCatalogo.Criar(item.Codigo, item.Versao, item.Tipo, JsonSerializer.Deserialize<JsonElement>(item.DeclaracaoDaRegraJson),
            JsonSerializer.Deserialize<JsonElement>(item.InvariantesJson), item.BaseLegal);
    }
}
