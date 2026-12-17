namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Faz o processo declarar uma etapa cuja nota vem do ENEM, condição para a regra de homologação confirmar o INEP.</summary>
internal static class EtapaDaNotaDoEnemDeTeste
{
    /// <summary>Classificação pela média ponderada com o quadro de pesos por área do ENEM, que a etapa com a nota do ENEM exige.</summary>
    internal static ConfiguracaoClassificacao ClassificacaoPelosPesosDoEnem() => ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
    {
        RegraCalculo = RegrasDoCatalogoDeTeste.MediaPonderada.Referencia(),
        RegraArredondamento = RegrasDoCatalogoDeTeste.Truncar.Referencia(),
        CasasArredondamento = 2,
        RegraOrdemAlocacao = RegrasDoCatalogoDeTeste.PrimeiraOpcaoPrioritaria.Referencia(),
        BaseadoEmEnem = true,
        ResolucaoPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Resolucao,
        QuadroPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Completo(),
        EscalaNotaFinal = 100m,
    }).Value!;

    /// <summary>Troca as etapas do processo por uma única etapa «etapa» com a nota do ENEM e põe a oferta no grupo de área do ENEM que a publicação exige.</summary>
    internal static void SubstituirEtapasPorNotaDoEnem(ProcessoSeletivo processo)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!,
            new IdentificacaoDaEtapa("Nota do ENEM", CaraterEtapa.Classificatoria,
                TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "NOTA_ENEM", "Nota do ENEM", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: true, exigeCorrecaoIndependente: false).Value!,
                1, "RESULTADO_FINAL"),
            new DeclaracaoDaAvaliacaoDaEtapa(1m, null, null, null, null, null, null)).Value!;

        etapa.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando("MODALIDADE", Operador.Igual, "AC"));
        DefinirOfertaNoGrupoDeAreaDoEnem(processo);
        Result gravacao = processo.DefinirEtapas([etapa], new([]));
        gravacao.IsSuccess.Should().BeTrue(string.Join("; ", gravacao.Errors.Select(static e => e.Field + e.Error.Code)));
    }

    /// <summary>O formulário pede a edição do ENEM e o processo admite as edições dadas, como a classificação pela nota do ENEM exige.</summary>
    internal static void DeclararEdicoesDoEnem(ProcessoSeletivo processo, params string[] edicoes)
    {
        processo.DefinirItens([DadoCitadoDeTeste.Item(TipoDeCampo.SimOuNao), FormularioDeTeste.CampoDaEdicaoDoEnem(2)]).IsSuccess.Should().BeTrue();
        processo.DefinirOpcoesDoDado(
            "EDICOES_DO_ENEM", [.. edicoes.Select(static (edicao, ordem) => new OpcaoNoDocumento(ordem, edicao, edicao))],
            null, edicoes.Length, new(true, true, [], "Nome do dado"), CatalogoDeLeiautesDoInep.Padrao)
            .IsSuccess.Should().BeTrue();
    }

    private static void DefinirOfertaNoGrupoDeAreaDoEnem(ProcessoSeletivo processo) =>
        processo.DefinirDistribuicaoVagas(
            [ProcessoSeletivoConformeBuilder.DistribuicaoAmplaConcorrencia(grupoAreaEnem: ("SAUDE_E_BIOLOGICAS", "Saúde e Biológicas"))],
            DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
}
