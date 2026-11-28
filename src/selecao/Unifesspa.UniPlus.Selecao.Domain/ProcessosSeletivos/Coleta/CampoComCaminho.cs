namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

/// <summary>Um campo de formulário que produz dado, com o caminho dele no formulário (<c>itens[2].fatoCodigo</c>).</summary>
public sealed record CampoComCaminho(string Caminho, string CodigoDoDado);
