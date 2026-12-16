namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class EtapaDeCorrecaoIndependenteDeTeste
{
    // Só a quantidade de corretores, lida do cadastro, impede congelar.
    internal static EtapaProcesso Criar()
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(
            ChaveLocal.Criar("etapa").Value!,
            new IdentificacaoDaEtapa(
                Nome: "Redação",
                Carater: CaraterEtapa.Classificatoria,
                TipoEtapa: TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "REDACAO", "Redação", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: true).Value!,
                Ordem: 50,
                FaseCodigo: "RESULTADO_FINAL"),
            new DeclaracaoDaAvaliacaoDaEtapa(
                Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: 0.5m, FormaDeAvaliacao: FormaDeAvaliacao.Humana,
                RegraConsolidacao: ProcessoConformeFactory.Regra(RegraDeApuracaoDaAvaliacao.CorrecaoIndependente.Codigo(), "c"), EscalaDeAtendimento: null)).Value!;
        return DeclararPublicoEBanca(etapa);
    }
    private static EtapaProcesso DeclararPublicoEBanca(EtapaProcesso etapa)
    {
        etapa.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando("MODALIDADE", Operador.Igual, "AC"));
        etapa.DefinirBancas([BancasDeTeste.DeRecursosDaEtapa()]);
        return etapa;
    }

}
