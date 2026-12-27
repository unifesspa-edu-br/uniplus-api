namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

/// <summary>A banca de etapa que avalia o mérito por ato individual, e a configuração publicada em que ela está.</summary>
internal static class BancaQueAvaliaCadastrosDeTeste
{
    internal const string Fase = "ANALISE";

    /// <summary>A chave da fase da configuração, que a chamada informa.</summary>
    internal const string ChaveDaFase = "fase_nota";

    internal static BancaDaEtapa Criar(int? limite = null, string? forma = "ESCOLHA_DO_AVALIADOR", TipoDeBanca tipo = TipoDeBanca.Entrevista,
        ModoDeDeliberacao modo = ModoDeDeliberacao.AtoIndividual)
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(Chave("banca_da_etapa"), TiposDeBancaCopiadosDeTeste.De(tipo),
            modo == ModoDeDeliberacao.AtoIndividual ? AtoIndividual() : Colegiada());
        return banca.DeclararDistribuicaoDosCadastros(limite, forma, "Entrevista 1").IsSuccess
            ? banca : throw new InvalidOperationException("A distribuição de teste é inválida.");
    }

    /// <summary>A banca de um ato individual com o identificador que outro cenário já usa.</summary>
    internal static BancaDaEtapa ComId(Guid id, TipoDeBanca tipo) =>
        BancaDaEtapa.ReconstruirDosDadosSalvos(Chave("banca_da_etapa"), id, TiposDeBancaCopiadosDeTeste.De(tipo), AtoIndividual());

    internal static BancaDaEtapa QueConfereEPedeReenvio() => BancaDaEtapa.Criar(Chave("banca_da_etapa"),
        TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.PreAnaliseDocumental, PapelDaBanca.ConfereEPedeReenvio), AtoIndividual());

    internal static ConfiguracaoPublicada Configuracao(params BancaDaEtapa[] bancas) =>
        ConfiguracaoComConsultaAoInepDeTeste.Configuracao([FaseSemHomologacao(Fase, BancaDeHomologacao("banca_da_fase"))],
            Etapa("entrevista", "ENTREVISTA", notaDeOrigemNoEnem: false, Fase, bancas));

    internal static RegraDeDeliberacao Colegiada() => RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
        ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), 3, 1, new(2, CriterioDeVotacao.MaioriaSimples.Codigo(),
            DesempateDaVotacao.VotoDaPresidencia.Codigo(), EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(), null))).Value!;

    internal static RegraDeDeliberacao AtoIndividual() => RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
        ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!;
}
