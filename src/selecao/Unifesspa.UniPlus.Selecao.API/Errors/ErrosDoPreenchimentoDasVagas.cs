namespace Unifesspa.UniPlus.Selecao.API.Errors;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal static class ErrosDoPreenchimentoDasVagas
{
    internal static IEnumerable<KeyValuePair<string, DomainErrorMapping>> Mapeamentos() =>
        MapeamentosObrigatorios().Concat(MapeamentosDaRegra()).Concat(MapeamentosDasModalidades());

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> MapeamentosObrigatorios() =>
    [
        new(PreenchimentoDasVagasErrorCodes.PreenchimentoNaoDeclarado, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.PreenchimentoNaoDeclarado, "Declare o preenchimento das vagas")),
        new(PreenchimentoDasVagasErrorCodes.OrdemDeRemanejamentoAntigaNaoAceita, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.OrdemDeRemanejamentoAntigaNaoAceita, "Ordem de remanejamento antiga não aceita")),
        new(PreenchimentoDasVagasErrorCodes.RegraDeOcupacaoObrigatoria, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.RegraDeOcupacaoObrigatoria, "Informe a regra de ocupação")),
        new(PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria, "Informe a regra do momento do remanejamento")),
        new(PreenchimentoDasVagasErrorCodes.RegraDoQuadroObrigatoria, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.RegraDoQuadroObrigatoria, "Informe a regra do quadro de remanejamento")),
        new(PreenchimentoDasVagasErrorCodes.OrdemDeOcupacaoObrigatoria, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.OrdemDeOcupacaoObrigatoria, "Informe a ordem de ocupação")),
        new(PreenchimentoDasVagasErrorCodes.QuadroDeRemanejamentoObrigatorio, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.QuadroDeRemanejamentoObrigatorio, "Informe o quadro de remanejamento")),
        new(PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.CodigoDeModalidadeInvalido, "Código de modalidade inválido")),
        new(PreenchimentoDasVagasErrorCodes.ModalidadeRepetidaNaOrdem, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.ModalidadeRepetidaNaOrdem, "Modalidade repetida na ordem de ocupação")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> MapeamentosDaRegra() =>
    [
        new(PreenchimentoDasVagasErrorCodes.AlocacaoNaoCombinaComOMomento, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.AlocacaoNaoCombinaComOMomento, "A ordem de alocação e o momento do remanejamento não combinam")),
        new(PreenchimentoDasVagasErrorCodes.LinhaRepetida, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.LinhaRepetida, "Modalidade repetida no quadro")),
        new(PreenchimentoDasVagasErrorCodes.DestinoRepetido, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.DestinoRepetido, "Destino repetido na linha")),
        new(PreenchimentoDasVagasErrorCodes.DestinoIgualAModalidade, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.DestinoIgualAModalidade, "Destino igual à modalidade")),
        new(PreenchimentoDasVagasErrorCodes.RegraNaoEncontrada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.RegraNaoEncontrada, "Regra não encontrada")),
        new(PreenchimentoDasVagasErrorCodes.RegraDeTipoDiferente, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.RegraDeTipoDiferente, "Regra de tipo diferente")),
        new(PreenchimentoDasVagasErrorCodes.OrdemDivergeDaRegra, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.OrdemDivergeDaRegra, "Ordem de ocupação diferente da regra")),
        new(PreenchimentoDasVagasErrorCodes.LinhaDivergeDaRegra, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.LinhaDivergeDaRegra, "Linha diferente da regra")),
    ];

    private static IEnumerable<KeyValuePair<string, DomainErrorMapping>> MapeamentosDasModalidades() =>
    [
        new(PreenchimentoDasVagasErrorCodes.RegraDeConjuntoAbertoSemOfertaAberta, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.RegraDeConjuntoAbertoSemOfertaAberta, "Regra incompatível com as ofertas")),
        new(PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemPosicao, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemPosicao, "Modalidade ofertada sem posição")),
        new(PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemLinha, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemLinha, "Modalidade ofertada sem linha")),
        new(PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada, "Modalidade não ofertada")),
        new(PreenchimentoDasVagasErrorCodes.DestinoForaDoConjunto, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.DestinoForaDoConjunto, "Destino fora do conjunto")),
        new(PreenchimentoDasVagasErrorCodes.LinhaDivergeDoCadastroDaModalidade, new DomainErrorMapping(StatusCodes.Status422UnprocessableEntity, PreenchimentoDasVagasErrorCodes.LinhaDivergeDoCadastroDaModalidade, "Linha diferente do cadastro da modalidade")),
    ];
}
