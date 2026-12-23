namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Recusas dos cadastros que a banca recebeu para avaliar.</summary>
internal static class ErrosDaAvaliacaoDaConvocacao
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.avaliacao.nao_encontrada", "Cadastro não encontrado")),
        new(AvaliacaoDaConvocacaoErrorCodes.JaAtribuida, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.avaliacao.ja_atribuida", "Cadastro já atribuído")),
        new(AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.avaliacao.limite_atingido", "Limite de cadastros atingido")),
        new(FiltroPedidoDeCadastros.SituacaoInvalida, new DomainErrorMapping(StatusCodes.Status400BadRequest, "uniplus.selecao.avaliacao.filtro_de_situacao_invalido", "Situação do filtro inválida")),
        new(PreAnaliseErrorCodes.PrazoEncerrado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.pre_analise.prazo_encerrado", "Prazo de envio encerrado")),
        .. DoPedidoDeAtribuicao(),
        .. DaBusca(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaBusca() =>
    [
        new(AvaliacaoDaConvocacaoErrorCodes.TermoDaBuscaInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.avaliacao.termo_da_busca_invalido", "Texto da busca inválido")),
        new(FiltroPedidoDeCadastros.SituacaoDaBuscaInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.avaliacao.situacao_da_busca_invalida", "Situação da busca inválida")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DoPedidoDeAtribuicao() =>
    [
        new(AvaliacaoDaConvocacaoErrorCodes.NenhumaInformada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.avaliacao.nenhuma_informada", "Nenhum cadastro informado")),
        new(AvaliacaoDaConvocacaoErrorCodes.QuantidadeAcimaDoLimite, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.avaliacao.quantidade_acima_do_limite", "Cadastros demais no pedido")),
        new(AvaliacaoDaConvocacaoErrorCodes.Repetida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.avaliacao.repetida", "Cadastro repetido")),
        new(AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.avaliacao.justificativa_invalida", "Justificativa inválida")),
        new(AvaliacaoDaConvocacaoErrorCodes.DestinoIndisponivel, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.avaliacao.destino_indisponivel", "Pessoa escolhida indisponível")),
        new(AvaliacaoDaConvocacaoErrorCodes.AtribuicaoMudou, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.avaliacao.atribuicao_mudou", "A atribuição do cadastro mudou")),
    ];
}
