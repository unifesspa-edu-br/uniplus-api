namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

/// <summary>Uma configuração com a etapa da análise ligada à etapa em que a pré-análise é feita.</summary>
internal static class ConfiguracaoComPreAnaliseLigadaDeTeste
{
    private const string EtapaDaPreAnalise = "pre_analise";

    internal static ConfiguracaoPublicada Com(BancaDaEtapa analise, BancaDaEtapa preAnalise) =>
        Configuracao([FaseSemHomologacao(BancaQueAvaliaCadastrosDeTeste.Fase, BancaDeHomologacao("banca_da_fase"))],
            Etapa(EtapaDaPreAnalise, preAnalise, new(BancaDePreAnaliseDeTeste.FaseDaChamada, null, null)),
            Etapa("analise", analise, new(null, null, EtapaDaPreAnalise)));

    private static EtapaProcesso Etapa(string chave, BancaDaEtapa banca, VinculosDaPreAnalise vinculos)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(Chave(chave),
            new IdentificacaoDaEtapa(chave, CaraterEtapa.Conferencia,
                TipoEtapaSnapshot.CriarComCaracteristicas(Guid.CreateVersion7(), "CONFERENCIA", "Conferência", new(false, false, false, false, true)).Value!,
                1, BancaQueAvaliaCadastrosDeTeste.Fase, vinculos),
            new DeclaracaoDaAvaliacaoDaEtapa(null, null, null, null, null, null, null)).Value!;
        etapa.DefinirBancas([banca]);
        return etapa;
    }
}
