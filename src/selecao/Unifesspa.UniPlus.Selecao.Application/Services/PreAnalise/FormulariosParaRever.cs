namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os formulários que a banca confere na convocação, com o envio posterior à conclusão e o prazo de cada um.</summary>
internal static class FormulariosParaRever
{
    internal static FormularioConferido[] De(IReadOnlyList<FormularioDaChamada> daBanca,
        IReadOnlyList<ComprovanteInscricao> emitidos, (Guid ConvocacaoId, DateTimeOffset ConcluidaEm) conclusao,
        DateTimeOffset instante) =>
        [
            .. daBanca.Select(formulario => new FormularioConferido(
                emitidos.Any(comprovante => comprovante.ConvocacaoId == conclusao.ConvocacaoId
                    && comprovante.Instante > conclusao.ConcluidaEm
                    && comprovante.FormularioCodigo == formulario.Formulario.Codigo.Valor),
                formulario.Prazo.PosicaoDe(instante) != PosicaoNaJanela.Depois)),
        ];
}
