namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Results;

public static class ReexameDoRecursoErrorCodes
{
    public const string NaoEncontrado = "uniplus.selecao.recurso.reexame_nao_encontrado";
    public const string JaConcluido = "uniplus.selecao.recurso.reexame_ja_concluido";
    public const string ArquivoEmVerificacao = "uniplus.selecao.recurso.arquivo_em_verificacao";
}

public static class ReexameDoRecursoErrors
{
    public static DomainError NaoEncontrado() => new(ReexameDoRecursoErrorCodes.NaoEncontrado, "Reexame não encontrado.");

    public static DomainError JaConcluido() =>
        new(ReexameDoRecursoErrorCodes.JaConcluido, "O reexame deste documento já foi concluído.");

    public static DomainError ArquivoEmVerificacao() => new(
        ReexameDoRecursoErrorCodes.ArquivoEmVerificacao, "O arquivo ainda está em verificação de segurança. Conclua este documento depois.");
}
