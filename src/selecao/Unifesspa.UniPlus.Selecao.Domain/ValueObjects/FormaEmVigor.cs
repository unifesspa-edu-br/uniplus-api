namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>A forma de encaminhamento que vale agora para uma análise.</summary>
/// <param name="Forma">A forma que vale.</param>
/// <param name="Revisao">O número da definição que a fixou; zero enquanto a unidade não definiu nenhuma.</param>
public sealed record FormaEmVigor(FormaDeEncaminhamento Forma, int Revisao)
{
    /// <summary>O que vale enquanto a unidade não define a forma: a unidade indica a banca de cada pessoa.</summary>
    public static FormaEmVigor SemDefinicao { get; } = new(FormaDeEncaminhamento.Manual, 0);

    public bool Definida => Revisao > 0;

    /// <summary>O selo que a consulta devolve e a definição seguinte repete, para mostrar o que a unidade leu antes de decidir.</summary>
    public string ETag => $"\"{Revisao.ToString(CultureInfo.InvariantCulture)}\"";

    /// <summary>
    /// Se definir a forma dada muda o que está registrado. A primeira definição sempre muda, mesmo quando repete a que já valia:
    /// passa a ser uma decisão da unidade.
    /// </summary>
    public bool MudaPara(FormaDeEncaminhamento forma) => !Definida || forma != Forma;

    /// <summary>Exige que a unidade diga que revisão leu. Quem aceita qualquer revisão não disse nenhuma.</summary>
    /// <returns>Falha <see cref="FormaDeEncaminhamentoErrorCodes.RevisaoNaoInformada"/> quando a revisão não veio ou qualquer uma serve.</returns>
    public static Result ExigirRevisaoInformada(PrecondicaoIfMatch lida)
    {
        ArgumentNullException.ThrowIfNull(lida);

        return lida is { Presente: true, EhCuringa: false }
            ? Result.Success()
            : Result.Failure(new DomainError(FormaDeEncaminhamentoErrorCodes.RevisaoNaoInformada, "Recarregue a página e tente de novo."));
    }

    /// <summary>Confere se a forma em vigor ainda é a que a unidade leu antes de decidir.</summary>
    /// <returns>Falha <see cref="FormaDeEncaminhamentoErrorCodes.Desatualizada"/> quando outra definição foi registrada depois da leitura.</returns>
    public Result ConferirRevisao(PrecondicaoIfMatch lida)
    {
        ArgumentNullException.ThrowIfNull(lida);

        return lida.Casa(ETag)
            ? Result.Success()
            : Result.Failure(new DomainError(FormaDeEncaminhamentoErrorCodes.Desatualizada,
                $"O modo em vigor agora é «{Forma.Rotulo()}». Recarregue a página antes de mudar."));
    }
}
