namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Decide quem recebe o acréscimo do Fator de Atenuação das Desigualdades de Acesso (ADR-0142).</summary>
internal static class DireitoAoAcrescimo
{
    /// <returns>O acréscimo do processo, para quem tem direito a ele; nulo quando o processo não o aplica ou a pessoa não tem direito.</returns>
    /// <exception cref="InvalidOperationException">A versão publicada ou a leitura da inscrição não trouxe o que decide o direito.</exception>
    internal static ConfiguracaoDoFada? De(ConfiguracaoDoFada? fada, DadosDaInscricaoNoCalculo inscricao)
    {
        if (fada is null)
            return null;
        string codigo = fada.DadoElegibilidadeCodigo
            ?? throw new InvalidOperationException("O Fator de Atenuação das Desigualdades de Acesso não declara o dado que decide quem recebe o acréscimo.");
        if (!inscricao.Dados.TryGetValue(codigo, out DadoResolvido? dado))
            throw new InvalidOperationException($"{inscricao}: o dado {codigo}, que decide o acréscimo, não foi lido.");
        return TemDireito(dado, codigo, inscricao) ? fada : null;
    }

    // Só o valor verdadeiro dá o acréscimo: o dado sem resposta, que não se aplica ou ainda não conhecido não dá.
    private static bool TemDireito(DadoResolvido dado, string codigo, DadosDaInscricaoNoCalculo inscricao) => dado switch
    {
        { Estado: not EstadoDado.Resolvido } => false,
        { Valor.ValueKind: JsonValueKind.True } => true,
        { Valor.ValueKind: JsonValueKind.False } => false,
        _ => throw new InvalidOperationException($"{inscricao}: o dado {codigo}, que decide o acréscimo, não é verdadeiro nem falso."),
    };
}
