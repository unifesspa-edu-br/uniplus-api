namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>Descreve a evidência da consulta ao INEP para quem lê a apuração.</summary>
public static class DescricaoDaEvidenciaDoInep
{
    public static string Descrever(EvidenciaDoRetornoDoInep evidencia)
    {
        ArgumentNullException.ThrowIfNull(evidencia);
        return evidencia.Forma switch
        {
            FormaDaEvidenciaDoInep.EdicaoNaoIndicada => $"A edição {evidencia.EdicaoDoExame} não foi indicada na inscrição.",
            FormaDaEvidenciaDoInep.InscricoesAindaAbertas => "A consulta aguarda o encerramento das inscrições e um envio posterior.",
            FormaDaEvidenciaDoInep.InscricaoForaDoUltimoEnvio => $"A inscrição não consta no último envio da edição {evidencia.EdicaoDoExame}.",
            FormaDaEvidenciaDoInep.ConsultaIncompleta => $"O retorno da edição {evidencia.EdicaoDoExame} tem {evidencia.PartesRecebidas} de {evidencia.TotalDePartes} partes recebidas.",
            FormaDaEvidenciaDoInep.ConsultaAindaNaoGerada => "A consulta aguarda um envio gerado depois do encerramento das inscrições.",
            FormaDaEvidenciaDoInep.ConflitoPendente => $"Há conflito pendente no retorno da edição {evidencia.EdicaoDoExame}.",
            FormaDaEvidenciaDoInep.ComResultado => $"Há resultado no retorno do INEP para a edição {evidencia.EdicaoDoExame}.",
            FormaDaEvidenciaDoInep.SemResultado => $"Não há resultado no retorno do INEP para a edição {evidencia.EdicaoDoExame}.",
            _ => throw new ArgumentOutOfRangeException(nameof(evidencia)),
        };
    }
}
