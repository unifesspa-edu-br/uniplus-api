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
        new(AvaliacaoDaConvocacaoErrorCodes.Reservada, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.avaliacao.reservada", "Cadastro reservado")),
        new(FiltroPedidoDeCadastros.SituacaoInvalida, new DomainErrorMapping(StatusCodes.Status400BadRequest, "uniplus.selecao.avaliacao.filtro_de_situacao_invalido", "Situação do filtro inválida")),
        new(PreAnaliseErrorCodes.PrazoEncerrado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.pre_analise.prazo_encerrado", "Prazo de envio encerrado")),
        .. DoPedidoDeAtribuicao(),
        .. DaBusca(),
        .. DaPreAnalise(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaBusca() =>
    [
        new(AvaliacaoDaConvocacaoErrorCodes.TermoDaBuscaInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.avaliacao.termo_da_busca_invalido", "Texto da busca inválido")),
        new(FiltroPedidoDeCadastros.SituacaoDaBuscaInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.avaliacao.situacao_da_busca_invalida", "Situação da busca inválida")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> DaPreAnalise() =>
    [
        new(PreAnaliseErrorCodes.JaConcluida, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.pre_analise.ja_concluida", "A pré-análise já foi concluída")),
        new(PreAnaliseErrorCodes.NaoConcluida, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.pre_analise.nao_concluida", "A pré-análise não está concluída")),
        new(PreAnaliseErrorCodes.SemReenvioParaRever, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.pre_analise.sem_reenvio_para_rever", "Não há reenvio para rever")),
        new(PreAnaliseErrorCodes.MotivoNaoInformado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.pre_analise.motivo_nao_informado", "Motivo não informado")),
        new(PreAnaliseErrorCodes.MotivoNaoSeAplica, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.pre_analise.motivo_nao_se_aplica", "Motivo que não se aplica")),
        new(PreAnaliseErrorCodes.QuemConcluiuForaDeExercicio, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.pre_analise.quem_concluiu_fora_de_exercicio", "Quem pré-analisou não está em exercício")),
        new(PedidoDeReenvioErrorCodes.ItemDesconhecido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.pedido_de_reenvio.item_desconhecido", "Item que não está em conferência")),
        new(PedidoDeReenvioErrorCodes.ItemRepetido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.pedido_de_reenvio.item_repetido", "Item informado mais de uma vez")),
        new(PedidoDeReenvioErrorCodes.TextoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.pedido_de_reenvio.texto_invalido", "Texto do pedido inválido")),
        new(PedidoDeReenvioErrorCodes.JaRegistrado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.pedido_de_reenvio.ja_registrado", "O reenvio deste item já foi pedido")),
        new(PedidoDeReenvioErrorCodes.QuantidadeAcimaDoLimite, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.pedido_de_reenvio.quantidade_acima_do_limite", "Pedidos demais")),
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
