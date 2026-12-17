namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

public static class DecisaoDoRecebimentoDoRetorno
{
    public static EfeitoDoRecebimentoDoRetorno Decidir(SituacaoDoArquivoNaParte situacao, bool envioEhOAtual) =>
        situacao switch
        {
            SituacaoDoArquivoNaParte.JaRecebidoNaParte => EfeitoDoRecebimentoDoRetorno.SemEfeito,
            SituacaoDoArquivoNaParte.ImportadoSemRecebimentoNaParte when envioEhOAtual => EfeitoDoRecebimentoDoRetorno.RegistrarSoORecebimento,
            SituacaoDoArquivoNaParte.NuncaImportado when envioEhOAtual => EfeitoDoRecebimentoDoRetorno.RegistrarLoteERecebimento,
            SituacaoDoArquivoNaParte.ImportadoSemRecebimentoNaParte or SituacaoDoArquivoNaParte.NuncaImportado => EfeitoDoRecebimentoDoRetorno.RecusarEnvioSuperado,
            _ => throw new ArgumentOutOfRangeException(nameof(situacao))
        };
}
