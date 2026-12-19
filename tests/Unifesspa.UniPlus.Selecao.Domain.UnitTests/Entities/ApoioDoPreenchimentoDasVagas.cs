namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;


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
    internal static PreenchimentoDeclarado DeclaradoAcEPcd(bool invertido = false) => RegrasDoPreenchimentoDeTeste.DaSemente(4,
        invertido ? ["PCD", "AC"] : ["AC", "PCD"],
        invertido ? [new("PCD", ["AC"]), new("AC", null)] : [new("AC", null), new("PCD", ["AC"])]);

    internal static ConfiguracaoDistribuicaoVagas Oferta() => ApoioDasModalidadesOfertadas.Oferta(
        [ApoioDasModalidadesOfertadas.Ampla(), ApoioDasModalidadesOfertadas.AcaoAfirmativa("PCD", PredicadoDnf.SemClausula)], OfertaCursoDeTeste.Medicina);

    internal static ModalidadeSelecionada Cruzada(string codigo, string par, string? destinoFinal) =>
        ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.AcaoAfirmativa, ComposicaoVagasModalidade.SuplementarAoTotal) with { RegraRemanejamento = RegraRemanejamentoModalidade.Cruzado, RemanejamentoPar = par, RemanejamentoFallback = destinoFinal, BaseLegal = "base legal" }, 10).Value!;

    internal static ConfiguracaoDistribuicaoVagas OfertaFederal(ModalidadeSelecionada[] modalidades) =>
        ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(), DistribuicaoDeVagasDeTeste.DaLeiDeCotas() with
        {
            VagasOfertadasBase = 10 * modalidades.Length,
            Modalidades = modalidades,
        }, new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;

    internal static ConfiguracaoDistribuicaoVagas OfertaDoConjuntoFechado(int indice, string?[] ordem)
    {
        ModalidadeSelecionada[] modalidades = [.. ordem.Select(codigo => indice < 2 && codigo == "AC" ? DistribuicaoDeVagasDeTeste.AmplaConcorrencia() : indice < 2 && codigo != "AC_PCD" ? DistribuicaoDeVagasDeTeste.Federal(codigo!) : ModalidadeDoConjunto(codigo!))];
        return indice < 2 ? OfertaFederal(modalidades) : ApoioDasModalidadesOfertadas.Oferta(modalidades, OfertaCursoDeTeste.Medicina);
    }

    internal static (string?[] Ordem, LinhaDeclarada[] Linhas, ConfiguracaoDistribuicaoVagas Oferta) ConjuntoFechado(int indice)
    {
        (string?[] ordem, LinhaDeclarada[] linhas) = RegrasDoPreenchimentoDeTeste.Itens(
            RegrasDoPreenchimentoDeTeste.RegraDaSemente(TipoRegra.RegraQuadroRemanejamento, indice).DeclaracaoDaRegra);
        return (ordem, linhas, OfertaDoConjuntoFechado(indice, ordem));
    }

    internal static ModalidadeSelecionada ModalidadeDoConjunto(string codigo) => codigo switch
    {
        "AC" => ApoioDasModalidadesOfertadas.Ampla(),
        "AC_I" => Cruzada("AC_I", "AC_Q", null),
        "AC_Q" => Cruzada("AC_Q", "AC_I", null),
        "AC_PCD" => ApoioDasModalidadesOfertadas.AcaoAfirmativa(codigo, PredicadoDnf.SemClausula),
        _ => ApoioDasModalidadesOfertadas.CotaDaLei(codigo, PredicadoDnf.SemClausula),
    };

}
