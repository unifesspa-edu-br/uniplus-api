namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A pré-análise que confere os formulários da fase de inscrição e as etapas das bancas que vêm depois dela.</summary>
internal static class EtapasComPreAnaliseDeTeste
{
    private const string FaseDeInscricao = "fase";

    private static readonly DeclaracaoDaAvaliacaoDaEtapa SemNota = new(null, null, null, null, null, null, null);

    internal static EtapaProcesso PreAnalise(int ordem)
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.CriarComCaracteristicas(
            Guid.CreateVersion7(), "PRE_ANALISE_DE_TESTE", "Pré-análise de teste", new(false, false, false, false, true)).Value!;
        return EtapaProcesso.Criar(BancasDaChamadaDeTeste.Chave("pre_analise"), new IdentificacaoDaEtapa(
            "Pré-análise", CaraterEtapa.Conferencia, tipo, ordem, "HABILITACAO", new VinculosDaPreAnalise(FaseDeInscricao, null, null)), SemNota).Value!;
    }

    /// <summary>Uma etapa com a banca do tipo informado, ligada à pré-análise quando ela é informada.</summary>
    internal static EtapaProcesso ComBanca(TipoDeBanca tipo, int ordem, EtapaProcesso? preAnalise)
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(ordem, null, BancasDaChamadaDeTeste.Banca($"banca_{ordem}", tipo));
        if (preAnalise is not null) LigarAPreAnalise(etapa, preAnalise);
        return etapa;
    }

    internal static void LigarAPreAnalise(EtapaProcesso etapa, EtapaProcesso preAnalise)
    {
        IdentificacaoDaEtapa ligada = new(etapa.Nome, etapa.Carater, etapa.TipoEtapa, etapa.Ordem, etapa.FaseCodigo,
            new VinculosDaPreAnalise(null, null, preAnalise.Chave.Valor));
        if (etapa.AtualizarDados(ligada, SemNota).IsFailure) throw new InvalidOperationException("A ligação de teste à pré-análise é inválida.");
    }
}
