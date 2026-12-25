namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

internal static class ErrosDaComposicaoDaBanca
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
    [
        new(ComposicaoDaBancaErrorCodes.FuncaoIncompativel, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.funcao_incompativel", "A função exige titularidade válida")),
        new(ComposicaoDaBancaErrorCodes.VigenciaInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.vigencia_invalida", "A vigência é inválida")),
        new(ComposicaoDaBancaErrorCodes.PessoaRepetidaNaComposicao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.pessoa_repetida_na_composicao", "A pessoa já consta na composição")),
        new(ComposicaoDaBancaErrorCodes.ImpedidaPorInscricaoNoProcesso, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.impedida_por_inscricao_no_processo", "A pessoa tem inscrição enviada no processo")),
        new(ComposicaoDaBancaErrorCodes.DesignacaoJaRegistrada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.designacao_ja_registrada", "A designação já foi registrada")),
        new(ComposicaoDaBancaErrorCodes.DesignacaoEmMontagem, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.designacao_em_montagem", "A designação ainda está em montagem")),
        new(ComposicaoDaBancaErrorCodes.DesignacaoJaRevogada, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.banca.designacao_ja_revogada", "A designação já foi revogada")),
        new(ComposicaoDaBancaErrorCodes.DesignacaoNaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.banca.designacao_nao_encontrada", "A designação não foi encontrada")),
        new(ComposicaoDaBancaErrorCodes.ConflitoDeConcorrencia, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.banca.conflito_de_concorrencia", "A banca foi alterada por outra pessoa; tente novamente", RetryableConflict: true)),
        new(ComposicaoDaBancaErrorCodes.PeriodoSobreposto, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.periodo_sobreposto", "O período se sobrepõe ao de outra substituição")),
        .. MapeamentosDaSubstituicao(),
        .. MapeamentosDaConfirmacao(),
        .. MapeamentosDoPedido(),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> MapeamentosDaConfirmacao() =>
    [
        new(ComposicaoDaBancaErrorCodes.ConfiguracaoNaoPublicada, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.banca.configuracao_nao_publicada", "A banca não consta na configuração publicada")),
        new(ComposicaoDaBancaErrorCodes.PortariaInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.portaria_invalida", "O número da portaria é inválido")),
        new(ComposicaoDaBancaErrorCodes.SemDesignacaoEmMontagem, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.sem_designacao_em_montagem", "Não há designação em montagem para confirmar")),
        new(ComposicaoDaBancaErrorCodes.TitularesForaDoDeclarado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.titulares_fora_do_declarado", "Os titulares não conferem com o declarado pela banca")),
        new(ComposicaoDaBancaErrorCodes.SuplentesAcimaDoDeclarado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.suplentes_acima_do_declarado", "Os suplentes passam do máximo declarado pela banca")),
        new(ComposicaoDaBancaErrorCodes.PresidenciaForaDoDeclarado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.presidencia_fora_do_declarado", "A presidência não confere com o declarado pela banca")),
        new(ComposicaoDaBancaErrorCodes.ViceForaDoDeclarado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.vice_fora_do_declarado", "A vice-presidência não confere com o declarado pela banca")),
        new(ComposicaoDaBancaErrorCodes.TitularEmBancaParalela, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.titular_em_banca_paralela", "A pessoa já atua em outra banca da mesma análise")),
        new(ComposicaoDaBancaErrorCodes.TitularForaDaBancaCompleta, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.titular_fora_da_banca_completa", "O titular não participa da banca completa")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> MapeamentosDaSubstituicao() =>
    [
        new(ComposicaoDaBancaErrorCodes.PeriodoForaDaVigencia, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.periodo_fora_da_vigencia", "O período está fora da vigência da designação")),
        new(ComposicaoDaBancaErrorCodes.PeriodoDaSubstituicaoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.periodo_da_substituicao_invalido", "O período da substituição é inválido")),
        new(ComposicaoDaBancaErrorCodes.SubstituidaNaoETitular, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.substituida_nao_e_titular", "A designação substituída não é de titular da banca")),
        new(ComposicaoDaBancaErrorCodes.FormaDaSubstitutaInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.forma_da_substituta_invalida", "Informe uma forma de substituta")),
        new(ComposicaoDaBancaErrorCodes.SubstitutaNaoEVice, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.substituta_nao_e_vice", "A designação substituta não é da vice-presidência")),
        new(ComposicaoDaBancaErrorCodes.SubstitutaNaoESuplente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.substituta_nao_e_suplente", "A designação substituta não é de suplente da banca")),
        new(ComposicaoDaBancaErrorCodes.AtuaEmBancaParalelaNoPeriodo, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.atua_em_banca_paralela_no_periodo", "A pessoa substituta já atua em outra banca da mesma análise")),
        new(ComposicaoDaBancaErrorCodes.MotivoInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.motivo_invalido", "O motivo é inválido")),
        new(ComposicaoDaBancaErrorCodes.SubstituicaoNaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.banca.substituicao_nao_encontrada", "A substituição não foi encontrada")),
        new(ComposicaoDaBancaErrorCodes.SubstituicaoSemEfeito, new DomainErrorMapping(StatusCodes.Status409Conflict, "uniplus.selecao.banca.substituicao_sem_efeito", "A substituição não pode ser encerrada")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> MapeamentosDoPedido() =>
    [
        new(ComposicaoDaBancaErrorCodes.ComposicaoNaoEncontrada, new DomainErrorMapping(StatusCodes.Status404NotFound, "uniplus.selecao.banca.nao_encontrada", "A banca não foi encontrada")),
        new(ComposicaoDaBancaErrorCodes.TitularidadeDesconhecida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.titularidade_desconhecida", "A titularidade informada não existe")),
        new(ComposicaoDaBancaErrorCodes.FuncaoDesconhecida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.funcao_desconhecida", "A função informada não existe")),
        new(ComposicaoDaBancaErrorCodes.IdentificacaoDaPessoaInvalida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.identificacao_da_pessoa_invalida", "A identificação da pessoa é inválida")),
        new(ComposicaoDaBancaErrorCodes.InicioDaVigenciaObrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, "uniplus.selecao.banca.inicio_da_vigencia_obrigatorio", "O início da vigência é obrigatório")),
    ];
}
