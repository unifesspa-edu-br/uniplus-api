namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

using Unifesspa.UniPlus.Kernel.Results;

public static class VotacaoDaBancaErrors
{
    public static DomainError DesignacaoIncompleta(int faltam) => new(VotacaoDaBancaErrorCodes.DesignacaoIncompleta,
        faltam == 1 ? "Falta 1 titular designado para a banca decidir." : $"Faltam {faltam} titulares designados para a banca decidir.");
    public static DomainError VotosInsuficientesParaEncerrar() => new(VotacaoDaBancaErrorCodes.VotosInsuficientesParaEncerrar,
        "Com esta quantidade de votos, a votação ainda não pode ser encerrada. Aguarde os votos que faltam.");
    public static DomainError NumeroEncerrado() => new(VotacaoDaBancaErrorCodes.NumeroEncerrado,
        "A votação informada não é a que está valendo. Atualize a página para ver a situação atual.");
    public static DomainError EmCurso() => new(VotacaoDaBancaErrorCodes.EmCurso,
        "A votação ainda está aberta. Registre o parecer depois da contagem dos votos.");
    public static DomainError SemLugar() => new(VotacaoDaBancaErrorCodes.SemLugar,
        "Você não ocupa, neste momento, um lugar com voto nesta banca. O suplente só vota quando substitui um integrante.");
    public static DomainError LugarJaVotou() => new(VotacaoDaBancaErrorCodes.LugarJaVotou,
        "O voto deste lugar da banca já foi registrado por outra pessoa.");
    public static DomainError SentidoInvalido() => new(VotacaoDaBancaErrorCodes.SentidoInvalido,
        "Informe se o voto é favorável ou desfavorável.");
    public static DomainError ObservacaoNaoInformada() => new(CodigosDeValidacao.Obrigatorio, "Informe a observação do voto.");
    public static DomainError VotoRepetido() => new(VotacaoDaBancaErrorCodes.VotoRepetido, "Este voto é igual ao que você já registrou.");
    public static DomainError FaltamVotos(int faltam) => new(VotacaoDaBancaErrorCodes.FaltamVotos,
        faltam == 1 ? "Falta 1 voto para encerrar a votação." : $"Faltam {faltam} votos para encerrar a votação.");
}
