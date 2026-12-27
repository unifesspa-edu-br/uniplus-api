namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// A conferência de quem assina, no instante de emitir o documento da fase. Cada posição é conferida de novo contra
/// o cadastro e a estrutura de agora, porque a lista que passou na configuração pode ter envelhecido. Quem não pode
/// assinar fica de fora do documento, com a causa; a emissão só é recusada quando ninguém da lista pode.
/// </summary>
internal static class ConferenciaDosAssinantesNaEmissao
{
    private const string CaminhoDaLista = "assinantes";

    /// <summary>A recusa da fase que não tem lista de assinantes.</summary>
    internal static FieldError SemLista { get; } = Recusa("O documento não é gerado sem assinantes, e a fase não tem ninguém na lista.");

    private static FieldError NinguemApto { get; } = Recusa("Ninguém da lista de assinantes da fase pode assinar o documento agora.");

    /// <returns>Cada posição da lista, na ordem dela; ou a recusa, seguida do ciclo na hierarquia quando é ele que impede a todos.</returns>
    internal static Result<AssinantesDaEmissao> Conferir(
        AssinantesDaFase assinantes, Guid unidadeDaFase,
        IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> cadastro, EstruturaDasUnidadesAtivas estrutura)
    {
        ArgumentNullException.ThrowIfNull(assinantes);
        ArgumentNullException.ThrowIfNull(cadastro);
        if (assinantes.Codigos.Count == 0)
            return Result<AssinantesDaEmissao>.ValidationFailure([SemLista]);
        (List<FieldError> pessoas, List<FieldError> autoridade) = RegrasDosAssinantes.Conferir(
            assinantes.Codigos, unidadeDaFase, cadastro, estrutura, CaminhoDaLista, caminhoDaFase: null);
        FieldError[] ciclo = [.. autoridade.Where(static erro => erro.Field is null)];
        Dictionary<string, CausaDoAssinantePulado> causas = CausasPorPosicao([.. pessoas, .. autoridade.Except(ciclo)]);
        PosicaoDoAssinante[] posicoes =
            [.. assinantes.Codigos.Select((codigo, indice) => Posicao(indice, codigo, cadastro, causas, ciclo.Length > 0))];
        return posicoes.OfType<AssinanteApto>().Any()
            ? CabendoNoAto(AssinantesDaEmissao.Criar(posicoes))
            : Result<AssinantesDaEmissao>.ValidationFailure([NinguemApto, .. ciclo]);
    }

    // O ato que publica o documento leva os nomes no campo «assinante»: nome cortado não se publica.
    private static Result<AssinantesDaEmissao> CabendoNoAto(AssinantesDaEmissao emissao)
    {
        int caracteres = AssinantesDaEmissao.NomesNoAto(emissao.Aptos).Length;
        return caracteres <= AtoDoProcesso.AssinanteMaxLength
            ? Result<AssinantesDaEmissao>.Success(emissao)
            : Result<AssinantesDaEmissao>.ValidationFailure([new(null, new DomainError(AssinantesErrorCodes.NomesAcimaDoLimiteDoAto,
                $"Os nomes de quem assina somam {caracteres} caracteres, e o ato aceita até {AtoDoProcesso.AssinanteMaxLength} no campo "
                + "«assinante». Reduza a lista de assinantes da fase."))]);
    }

    private static Dictionary<string, CausaDoAssinantePulado> CausasPorPosicao(IEnumerable<FieldError> recusas) =>
        recusas.ToDictionary(static recusa => recusa.Field!, static recusa => CausaDe(recusa.Error));

    // Com ciclo na hierarquia, a autoridade de ninguém pode ser conferida.
    private static PosicaoDoAssinante Posicao(
        int indice, string codigo, IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> cadastro,
        Dictionary<string, CausaDoAssinantePulado> causas, bool haCiclo)
    {
        if (causas.TryGetValue($"{CaminhoDaLista}[{indice}]", out CausaDoAssinantePulado causa))
            return new AssinantePulado(indice + 1, causa);
        return haCiclo ? new AssinantePulado(indice + 1, CausaDoAssinantePulado.SemAutoridade) : new AssinanteApto(indice + 1, codigo, cadastro[codigo].Nome);
    }

    private static CausaDoAssinantePulado CausaDe(DomainError erro) => erro.Code switch
    {
        AssinantesErrorCodes.Repetido => CausaDoAssinantePulado.Repetido,
        AssinantesErrorCodes.NaoCadastrado => CausaDoAssinantePulado.NaoCadastrado,
        AssinantesErrorCodes.Inativo => CausaDoAssinantePulado.Inativo,
        AssinantesErrorCodes.SemAceiteVigente => CausaDoAssinantePulado.SemAceiteVigente,
        AssinantesErrorCodes.SemAutoridadePelaUnidadeDaFase => CausaDoAssinantePulado.SemAutoridade,
        _ => throw new InvalidOperationException($"A recusa {erro.Code} não é de uma posição da lista de assinantes."),
    };

    private static FieldError Recusa(string mensagem) => new(null, new DomainError(AssinantesErrorCodes.EmissaoSemAssinantes, mensagem));
}
