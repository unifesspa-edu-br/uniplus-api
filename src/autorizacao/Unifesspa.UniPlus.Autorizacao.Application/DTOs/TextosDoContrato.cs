namespace Unifesspa.UniPlus.Autorizacao.Application.DTOs;

/// <summary>Descrições que o contrato publica nos campos que o domínio recusa quando ausentes ou nulos.</summary>
internal static class TextosDoContrato
{
    public const string DescricaoDaExigencia = "Obrigatório; informe se quem já tem acesso precisa aceitar a versão novamente. Ausente ou nulo é recusado (422).";

    public const string CampoObrigatorio = "Obrigatório; ausente ou nulo é recusado (422).";
}
