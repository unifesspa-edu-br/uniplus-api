namespace Unifesspa.UniPlus.Selecao.Domain.Portarias;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public static class PortariaErrors
{
    public static DomainError PessoaNaoEncontrada() => new(PortariaErrorCodes.PessoaNaoEncontrada, "A pessoa não consta na portaria.");
    public static DomainError PessoaNaoEscolhida() => new(PortariaErrorCodes.PessoaNaoEscolhida, "Escolha a pessoa na portaria.");
    public static DomainError NaoEncontrada() => new(PortariaErrorCodes.NaoEncontrada, "A portaria não foi encontrada.");
    public static DomainError NumeroRepetido() => new(PortariaErrorCodes.NumeroRepetido, "Já há uma portaria com este número no processo.");
    public static DomainError RevisaoNaoInformada() => new(PortariaErrorCodes.RevisaoNaoInformada, "Envie o cabeçalho If-Match com o ETag da portaria.");
    public static DomainError ContatoAlteradoAoMesmoTempo() =>
        new(PortariaErrorCodes.ContatoAlteradoAoMesmoTempo, "O contato foi alterado ao mesmo tempo. Leia de novo antes de alterar.");
    public static DomainError Desatualizada() => new(PortariaErrorCodes.Desatualizada, "A portaria mudou desde a sua leitura. Leia de novo antes de alterar.");
    public static DomainError PessoaSemConta() => new(PortariaErrorCodes.PessoaSemConta, "O CPF informado não tem uma conta ativa e única.");
    public static DomainError ContaDiferenteDaPessoa() => new(PortariaErrorCodes.ContaDiferenteDaPessoa, "O CPF informado é de uma conta diferente da pessoa desta portaria.");
    public static DomainError PessoaSemContato() => new(PortariaErrorCodes.PessoaSemContato, "Informe antes o telefone e o e-mail de contato da pessoa.");
    public static DomainError ContaSemEmailInstitucional() => new(PortariaErrorCodes.ContaSemEmailInstitucional, "A conta não tem e-mail institucional e por isso não recebe perfil.");
    public static DomainError TermoObrigatorio() => new(PortariaErrorCodes.TermoObrigatorio, "Anexe o termo de confidencialidade assinado pela pessoa.");
    public static DomainError PessoaEmBancaNaoEncerrada(string banca) => new(
        PortariaErrorCodes.PessoaEmBancaNaoEncerrada, $"A pessoa está na banca «{banca}», que não foi encerrada.");
    public static DomainError DesignacaoSemPortaria() => new(
        PortariaErrorCodes.DesignacaoSemPortaria, "Há integrante em montagem sem portaria. Retire da composição e inclua de novo.");
    public static DomainError NumeroInvalido() => new(PortariaErrorCodes.NumeroInvalido, "Informe o número da portaria com 1 a 60 caracteres válidos.");
    public static DomainError DataInvalida() => new(PortariaErrorCodes.DataInvalida, "Informe a data da portaria, até o dia de hoje.");
    public static DomainError AnaliseInvalida() => new(PortariaErrorCodes.AnaliseInvalida, "Informe ao menos uma análise, sem repetir.");
    public static DomainError NumeroEDataNaoMudam() => new(PortariaErrorCodes.NumeroEDataNaoMudam,
        "O número e a data da portaria não mudam depois que uma banca é confirmada com ela.");
    public static DomainError AnaliseEmUso() => new(PortariaErrorCodes.AnaliseEmUso, "A análise tem pessoas desta portaria e não pode ser retirada.");
    public static DomainError PessoaJaConsta() => new(PortariaErrorCodes.PessoaJaConsta, "A pessoa já consta na portaria.");
    public static DomainError PessoaRetirada() => new(PortariaErrorCodes.PessoaRetirada, "A pessoa foi retirada da portaria.");
    public static DomainError PessoaMudou() =>
        new(ConcorrenciaErrorCodes.Conflito, "A pessoa mudou na portaria. Repita o pedido.");
    public static DomainError NaoSeAplicaAAnalise() => new(PortariaErrorCodes.NaoSeAplicaAAnalise, "A portaria não se aplica a esta análise.");
    public static DomainError TermoInvalido() => new(PortariaErrorCodes.TermoInvalido, "O arquivo do termo não pode ser usado. Envie o arquivo de novo.");
    public static DomainError TermoNaoSubstituivel() => new(PortariaErrorCodes.TermoNaoSubstituivel,
        "O termo está em verificação ou já foi verificado e não pode ser trocado.");
    public static DomainError TermoAusente() => new(PortariaErrorCodes.TermoAusente, "A pessoa não tem o termo de confidencialidade anexado.");
    public static DomainError ArmazenamentoDosTermosIndisponivel() => new(PortariaErrorCodes.ArmazenamentoDosTermosIndisponivel,
        "O envio e a leitura do termo assinado estão indisponíveis neste momento. Tente mais tarde.");
    public static DomainError TermoEmVerificacao() => new(PortariaErrorCodes.TermoEmVerificacao, "O termo de confidencialidade ainda está em verificação.");
    public static DomainError TermoRecusado() => new(PortariaErrorCodes.TermoRecusado, "O termo de confidencialidade foi recusado. Anexe outro arquivo.");
    public static DomainError TelefoneInvalido() => new(PortariaErrorCodes.TelefoneInvalido, "Telefone inválido: informe o DDD e o número.");
    public static DomainError EmailDeContatoInvalido() => new(PortariaErrorCodes.EmailDeContatoInvalido, "Informe um e-mail de contato válido.");
}
