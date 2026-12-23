namespace Unifesspa.UniPlus.Ingresso.API.Errors;

using System.Diagnostics.CodeAnalysis;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;

[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes",
    Justification = "Instanciada via IServiceProvider.AddSingleton<IDomainErrorRegistration, IngressoDomainErrorRegistration>().")]
internal sealed class IngressoDomainErrorRegistration : IDomainErrorRegistration
{
    public IEnumerable<KeyValuePair<string, DomainErrorMapping>> GetMappings() =>
        [.. DoAcesso(), .. DaChamada(), .. DaProposta(), .. DoAdiamento()];

    private static KeyValuePair<string, DomainErrorMapping>[] DoAcesso() =>
    [
        new(ChamadaErrorCodes.SemPermissaoParaPublicar, new DomainErrorMapping(
            StatusCodes.Status403Forbidden, "uniplus.auth.forbidden", "Acesso negado")),
    ];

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

    private static KeyValuePair<string, DomainErrorMapping>[] DaProposta() =>
    [
        new(ChamadaErrorCodes.ClassificacaoNaoPublicada, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.chamada.classificacao_nao_publicada", "Resultado definitivo não publicado")),
        new(ChamadaErrorCodes.ClassificacaoSemCalculo, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.chamada.classificacao_sem_calculo", "Resultado definitivo sem cálculo da classificação")),
        new(ChamadaErrorCodes.ListaDeEsperaIndisponivel, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.chamada.lista_de_espera_indisponivel", "Chamada com lista de espera indisponível")),
        new(ChamadaErrorCodes.CursoNaoEncontrado, new DomainErrorMapping(
            StatusCodes.Status404NotFound, "uniplus.ingresso.chamada.curso_nao_encontrado", "Curso não encontrado")),
        new(ChamadaErrorCodes.PropostaMudou, new DomainErrorMapping(
            StatusCodes.Status409Conflict, "uniplus.ingresso.chamada.proposta_mudou", "A lista de convocados mudou")),
    ];

    private static KeyValuePair<string, DomainErrorMapping>[] DoAdiamento() =>
    [
        new(ChamadaErrorCodes.NaoEncontrada, new DomainErrorMapping(
            StatusCodes.Status404NotFound, "uniplus.ingresso.chamada.nao_encontrada", "Chamada não encontrada")),
        new(ChamadaErrorCodes.EnvioEncerrado, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.chamada.envio_encerrado", "O envio desta chamada já terminou")),
        new(ChamadaErrorCodes.NovoFimInvalido, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.chamada.novo_fim_invalido", "Novo fim do envio inválido")),
        new(ChamadaErrorCodes.MotivoDaProrrogacaoInvalido, new DomainErrorMapping(
            StatusCodes.Status422UnprocessableEntity, "uniplus.ingresso.chamada.motivo_da_prorrogacao_invalido", "Motivo do adiamento inválido")),
    ];
}
