namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// As recusas do cadastro de assinantes que não nascem no agregado. Nenhuma mensagem traz nome, CPF, contato, unidade
/// ou situação de quem já consta no cadastro.
/// </summary>
public static class RecusasDoCadastroDeAssinantes
{
    public static DomainError NaoEncontrado { get; } =
        new(CadastroDeAssinantesErrorCodes.NaoEncontrado, "O cadastro de assinante informado não existe.");

    public static DomainError CpfJaCadastrado { get; } =
        new(CadastroDeAssinantesErrorCodes.CpfJaCadastrado, "Já existe um cadastro de assinante com o CPF informado.");

    public static DomainError PrecondicaoRequerida { get; } =
        new(CadastroDeAssinantesErrorCodes.PrecondicaoRequerida, "Informe a versão do cadastro no cabeçalho If-Match.");

    public static DomainError PrecondicaoFalhou { get; } =
        new(CadastroDeAssinantesErrorCodes.PrecondicaoFalhou, "O cadastro mudou desde que foi lido. Consulte-o de novo.");

    public static DomainError PrecondicaoMalformada { get; } =
        new(CadastroDeAssinantesErrorCodes.PrecondicaoMalformada, "Informe no cabeçalho If-Match uma única versão forte do cadastro, como \"3\".");

    public static DomainError ConviteIndisponivel { get; } =
        new(CadastroDeAssinantesErrorCodes.ConviteIndisponivel, "O convite não está disponível.");

    public static DomainError ConviteSemPendencia { get; } =
        new(CadastroDeAssinantesErrorCodes.ConviteSemPendencia, "O convite só pode ser reenviado a quem está ativo e com o aceite pendente.");

    public static DomainError ConflitoDeConcorrencia { get; } =
        new(CadastroDeAssinantesErrorCodes.ConflitoDeConcorrencia, "O cadastro foi alterado ao mesmo tempo por outra operação. Tente novamente.");

    public static FieldError CampoNaoAceitaNulo(string campo) =>
        new(campo, new(CadastroDeAssinantesErrorCodes.CampoNaoAceitaNulo, "O campo não aceita nulo: omita-o para conservar o valor atual."));

    public static FieldError UnidadeNaoAtiva(string campo) =>
        new(campo, new(CadastroDeAssinantesErrorCodes.UnidadeNaoAtiva, "A unidade informada não existe ou não está ativa."));
}
