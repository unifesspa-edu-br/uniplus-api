namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê o preenchimento enviado na retificação com as ofertas vigentes.</summary>
public static class PreenchimentoDaRetificacao
{
    /// <summary>Lê o preenchimento e recusa a ordem de remanejamento antiga enviada junto.</summary>
    public static PreenchimentoLido Ler(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao, CadastrosCitadosNoDocumento cadastros)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(configuracao);
        VagasNoDocumento vagas = declaracoes.Vagas ?? new(null, []);
        CascataLida ordemAntiga = LeituraDaCascataDeRemanejamento.Ler(vagas.Cascata, cadastros);
        PreenchimentoLido lido = LeituraDoPreenchimentoDasVagas.ComOfertas(vagas, configuracao.Vagas.DistribuicaoVagas, cadastros);
        return lido with { Recusadas = [.. ordemAntiga.Recusadas, .. lido.Recusadas] };
    }
}
