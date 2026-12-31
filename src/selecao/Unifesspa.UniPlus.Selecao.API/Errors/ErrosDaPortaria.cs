namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

internal static class ErrosDaPortaria
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() => [.. DaPortaria(), .. DasPessoas(), .. DosContatos(), .. DosTermos()];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaPortaria() =>
    [
        new(PortariaErrorCodes.NaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.portaria.nao_encontrada", "A portaria não foi encontrada")),
        new(PortariaErrorCodes.NumeroInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.numero_invalido", "O número da portaria é inválido")),
        new(PortariaErrorCodes.DataInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.data_invalida", "A data da portaria é inválida")),
        new(PortariaErrorCodes.AnaliseInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.analise_invalida", "As análises da portaria são inválidas")),
        new(PortariaErrorCodes.NumeroRepetido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.numero_repetido", "O número da portaria já existe no processo")),
        new(PortariaErrorCodes.NumeroEDataNaoMudam, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.numero_e_data_nao_mudam", "O número e a data da portaria não mudam mais")),
        new(PortariaErrorCodes.AnaliseEmUso, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.analise_em_uso", "A análise está em uso na portaria")),
        new(PortariaErrorCodes.RevisaoNaoInformada, new DomainErrorMapping(StatusCodes.Status428PreconditionRequired, "uniplus.selecao.portaria.revisao_nao_informada", "Falta informar a versão lida da portaria")),
        new(PortariaErrorCodes.Desatualizada, new DomainErrorMapping(StatusCodes.Status412PreconditionFailed, "uniplus.selecao.portaria.desatualizada", "A portaria mudou depois da leitura")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DasPessoas() =>
    [
        new(PortariaErrorCodes.PessoaNaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.portaria.pessoa_nao_encontrada", "A pessoa não consta na portaria")),
        new(PortariaErrorCodes.PessoaNaoEscolhida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.pessoa_nao_escolhida", "Escolha a pessoa na portaria")),
        new(PortariaErrorCodes.PessoaSemConta, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.pessoa_sem_conta", "O CPF não tem conta")),
        new(PortariaErrorCodes.ContaDiferenteDaPessoa, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.conta_diferente_da_pessoa", "A conta não é a da pessoa")),
        new(PortariaErrorCodes.ContaSemEmailInstitucional, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.conta_sem_email_institucional", "A conta não tem e-mail institucional")),
        new(PortariaErrorCodes.PessoaEmBancaNaoEncerrada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.pessoa_em_banca_nao_encerrada", "A pessoa está em banca não encerrada")),
        new(PortariaErrorCodes.DesignacaoSemPortaria, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.designacao_sem_portaria", "Integrante sem portaria")),
        new(PortariaErrorCodes.PessoaJaConsta, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.pessoa_ja_consta", "A pessoa já consta na portaria")),
        new(PortariaErrorCodes.PessoaRetirada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.pessoa_retirada", "A pessoa foi retirada da portaria")),
        new(PortariaErrorCodes.NaoSeAplicaAAnalise, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.nao_se_aplica_a_analise", "A portaria não se aplica à análise da banca")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DosContatos() =>
    [
        new(PortariaErrorCodes.PessoaSemContato, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.pessoa_sem_contato", "A pessoa não tem contato")),
        new(PortariaErrorCodes.TelefoneInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.telefone_invalido", "O telefone de contato é inválido")),
        new(PortariaErrorCodes.EmailDeContatoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.email_de_contato_invalido", "O e-mail de contato é inválido")),
        new(PortariaErrorCodes.ContatoAlteradoAoMesmoTempo, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.concorrencia.conflito", "Conflito de concorrência", RetryableConflict: true)),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DosTermos() =>
    [
        new(PortariaErrorCodes.ArmazenamentoDosTermosIndisponivel, new DomainErrorMapping(StatusCodes.Status503ServiceUnavailable, "uniplus.selecao.portaria.armazenamento_dos_termos_indisponivel", "Envio e leitura do termo indisponíveis")),
        new(PortariaErrorCodes.TermoObrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.termo_obrigatorio", "Falta o termo assinado")),
        new(PortariaErrorCodes.TermoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.termo_invalido", "O termo enviado não serve")),
        new(PortariaErrorCodes.TermoNaoSubstituivel, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.termo_nao_substituivel", "O termo não pode ser trocado")),
        new(PortariaErrorCodes.TermoAusente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.termo_ausente", "Falta o termo assinado da pessoa")),
        new(PortariaErrorCodes.TermoEmVerificacao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.termo_em_verificacao", "O termo ainda está em verificação")),
        new(PortariaErrorCodes.TermoRecusado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.portaria.termo_recusado", "O termo foi recusado")),
    ];
}
