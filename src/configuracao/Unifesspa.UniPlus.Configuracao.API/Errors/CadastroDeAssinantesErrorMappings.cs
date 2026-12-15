namespace Unifesspa.UniPlus.Configuracao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;

/// <summary>
/// Mapeamentos HTTP dos erros do cadastro de pessoas que podem assinar documentos (ADR-0193). Nenhum título nomeia ou
/// descreve quem consta no cadastro: conflito, ausência e convite indisponível não revelam nome, CPF, contato, unidade
/// ou situação. Os códigos do aceite que a confirmação reduz a «convite indisponível» não têm mapeamento próprio.
/// </summary>
internal static class CadastroDeAssinantesErrorMappings
{
    private const string Prefixo = "uniplus.configuracao.cadastro_de_assinantes.";

    private static IReadOnlyList<KeyValuePair<string, DomainErrorMapping>> DeAcessoEPrecondicao { get; } =
    [
        Mapa(CadastroDeAssinantesErrorCodes.NaoEncontrado, StatusCodes.Status404NotFound, "nao_encontrado", "O cadastro de assinante informado não existe"),
        Mapa(CadastroDeAssinantesErrorCodes.ConviteIndisponivel, StatusCodes.Status404NotFound, "convite_indisponivel", "O convite não está disponível"),
        Mapa(CadastroDeAssinantesErrorCodes.PrecondicaoRequerida, StatusCodes.Status428PreconditionRequired, "precondicao_requerida", "A versão do cadastro precisa ser informada no If-Match"),
        Mapa(CadastroDeAssinantesErrorCodes.PrecondicaoMalformada, StatusCodes.Status400BadRequest, "precondicao_malformada", "O If-Match não traz uma única versão forte do cadastro"),
        Mapa(CadastroDeAssinantesErrorCodes.PrecondicaoFalhou, StatusCodes.Status412PreconditionFailed, "precondicao_falhou", "O cadastro mudou desde que foi lido"),
        new(CadastroDeAssinantesErrorCodes.ConflitoDeConcorrencia,
            new DomainErrorMapping(
                StatusCodes.Status409Conflict,
                Prefixo + "conflito_de_concorrencia",
                "O cadastro foi alterado ao mesmo tempo por outra operação",
                RetryableConflict: true)),
    ];

    private static IReadOnlyList<KeyValuePair<string, DomainErrorMapping>> DaDeclaracao { get; } =
    [
        Mapa(CadastroDeAssinantesErrorCodes.NomeObrigatorio, StatusCodes.Status422UnprocessableEntity, "nome_obrigatorio", "O nome do assinante é obrigatório"),
        Mapa(CadastroDeAssinantesErrorCodes.NomeTamanho, StatusCodes.Status422UnprocessableEntity, "nome_tamanho", "O tamanho do nome do assinante é inválido"),
        Mapa(CadastroDeAssinantesErrorCodes.CampoNaoAceitaNulo, StatusCodes.Status422UnprocessableEntity, "campo_nao_aceita_nulo", "O campo informado como nulo não pode ser apagado"),
        Mapa(CadastroDeAssinantesErrorCodes.UnidadeObrigatoria, StatusCodes.Status422UnprocessableEntity, "unidade_obrigatoria", "A unidade é obrigatória"),
        Mapa(CadastroDeAssinantesErrorCodes.UnidadeNaoAtiva, StatusCodes.Status422UnprocessableEntity, "unidade_nao_ativa", "A unidade informada não existe ou não está ativa"),
        Mapa(CadastroDeAssinantesErrorCodes.UnidadeDeDestinoIgualAtual, StatusCodes.Status422UnprocessableEntity, "unidade_de_destino_igual_atual", "A unidade de destino é a unidade atual do cadastro"),
    ];

    private static IReadOnlyList<KeyValuePair<string, DomainErrorMapping>> DaSituacao { get; } =
    [
        Mapa(CadastroDeAssinantesErrorCodes.CpfJaCadastrado, StatusCodes.Status409Conflict, "cpf_ja_cadastrado", "Já existe um cadastro de assinante com o CPF informado"),
        Mapa(CadastroDeAssinantesErrorCodes.PessoaJaAtiva, StatusCodes.Status409Conflict, "pessoa_ja_ativa", "O cadastro já está ativo"),
        Mapa(CadastroDeAssinantesErrorCodes.PessoaJaInativa, StatusCodes.Status409Conflict, "pessoa_ja_inativa", "O cadastro já está inativo"),
        Mapa(CadastroDeAssinantesErrorCodes.RemocaoDeQuemJaAceitou, StatusCodes.Status409Conflict, "remocao_de_quem_ja_aceitou", "Só se remove o cadastro de quem nunca aceitou o papel"),
        Mapa(CadastroDeAssinantesErrorCodes.ConviteSemPendencia, StatusCodes.Status409Conflict, "convite_sem_pendencia", "Só se reenvia o convite de quem está ativo e com o aceite pendente"),
    ];

    // Declarado depois das tabelas que agrega: a inicialização estática segue a ordem do texto.
    internal static readonly IReadOnlyList<KeyValuePair<string, DomainErrorMapping>> Todos =
    [
        .. DeAcessoEPrecondicao,
        .. DaDeclaracao,
        .. DaSituacao,
    ];

    private static KeyValuePair<string, DomainErrorMapping> Mapa(string codigoDeDominio, int status, string sufixo, string titulo) =>
        new(codigoDeDominio, new DomainErrorMapping(status, Prefixo + sufixo, titulo));
}
