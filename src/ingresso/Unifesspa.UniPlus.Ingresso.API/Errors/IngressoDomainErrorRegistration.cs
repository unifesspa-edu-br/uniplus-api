namespace Unifesspa.UniPlus.Ingresso.API.Errors;

using System.Diagnostics.CodeAnalysis;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;

[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
    Justification = "Instanciada via IServiceProvider.AddSingleton<IDomainErrorRegistration, IngressoDomainErrorRegistration>().")]
internal sealed class IngressoDomainErrorRegistration : IDomainErrorRegistration
{
    public IEnumerable<KeyValuePair<string, DomainErrorMapping>> GetMappings() => [.. DaChamada(), .. DaConvocacao()];

    private static KeyValuePair<string, DomainErrorMapping>[] DaChamada() =>
    [
        new(ChamadaErrorCodes.FaseSemChamadas, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.chamada.fase_sem_chamadas", "A fase não se organiza em chamadas")),
        new(ChamadaErrorCodes.NumeroJaUsado, new DomainErrorMapping(
            StatusCodes.Status409Conflict, "uniplus.ingresso.chamada.numero_ja_usado", "Já existe chamada com este número")),
        new(ChamadaErrorCodes.NumeroInvalido, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.chamada.numero_invalido", "Número da chamada inválido")),
        new(ChamadaErrorCodes.PeriodoInvalido, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.chamada.periodo_invalido", "Período de envio inválido")),
        new(ChamadaErrorCodes.ListaVazia, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.chamada.lista_vazia", "A chamada não tem convocados")),
        new(ChamadaErrorCodes.FormularioSemPrazo, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.chamada.formulario_sem_prazo", "Formulário obrigatório sem prazo de envio")),
    ];

    private static KeyValuePair<string, DomainErrorMapping>[] DaConvocacao() =>
    [
        new(ConvocacaoErrorCodes.InscricaoNaoEncontrada, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.convocacao.inscricao_nao_encontrada", "Inscrição não encontrada")),
        new(ConvocacaoErrorCodes.InscricaoRepetida, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.convocacao.inscricao_repetida", "Inscrição repetida na lista")),
        new(ConvocacaoErrorCodes.PosicaoInvalida, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.convocacao.posicao_invalida", "Posição inválida na lista")),
        new(ConvocacaoErrorCodes.OfertaForaDaInscricao, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.convocacao.oferta_fora_da_inscricao", "Curso não escolhido na inscrição")),
        new(ConvocacaoErrorCodes.OfertaForaDoEdital, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.convocacao.oferta_fora_do_edital", "Curso fora do edital vigente")),
        new(ConvocacaoErrorCodes.ModalidadeForaDaOferta, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.convocacao.modalidade_fora_da_oferta", "Modalidade não ofertada no curso")),
    ];
}
