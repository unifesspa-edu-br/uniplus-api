namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Descreve, a quem pode devolver, o prazo de cada formulário conferido e o que a devolução impede de enviar de novo.</summary>
public sealed class FormulariosDaPreAnaliseParaDevolver(IComprovanteDaInscricaoRepository comprovantes)
{
    internal async Task<IReadOnlyList<FormularioDaDevolucaoDto>> DescreverAsync(IReadOnlyList<FormularioDaChamada> conferidos,
        EncaminhamentoDaConvocacao encaminhamento, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        IReadOnlyList<ComprovanteInscricao> emitidos = await comprovantes
            .ListarDaInscricaoAsync(encaminhamento.InscricaoId, cancellationToken).ConfigureAwait(false);
        HashSet<string> enviados = [.. emitidos.Where(comprovante => comprovante.ConvocacaoId == encaminhamento.ConvocacaoId)
            .Select(static comprovante => comprovante.FormularioCodigo!)];
        return [.. conferidos.Select(formulario => Descrever(formulario, enviados, instante))];
    }

    private static FormularioDaDevolucaoDto Descrever(
        FormularioDaChamada formulario, HashSet<string> enviados, DateTimeOffset instante)
    {
        string codigo = formulario.Formulario.Codigo.Valor;
        bool encerrado = formulario.Prazo.PosicaoDe(instante) == PosicaoNaJanela.Depois;
        return new(codigo, formulario.Formulario.Titulo, formulario.Prazo.Fim, encerrado,
            !encerrado && formulario.Formulario.PermiteEnviarComOCadastroEmAnalise == false && enviados.Contains(codigo));
    }
}
