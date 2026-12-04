namespace Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;

using Unifesspa.UniPlus.Autorizacao.Domain.Enums;

public sealed record RecusaDoTextoFormatado(int Linha, MotivoDaRecusaDoTextoFormatado Motivo)
{
    public string Mensagem => Motivo switch
    {
        MotivoDaRecusaDoTextoFormatado.HtmlNoTexto => "HTML escrito no texto não é aceito.",
        MotivoDaRecusaDoTextoFormatado.Imagem => "Imagem não é aceita.",
        MotivoDaRecusaDoTextoFormatado.TrechoDeCodigo => "Código, entre crases, cercado ou recuado em quatro espaços, não é aceito.",
        MotivoDaRecusaDoTextoFormatado.TextoRiscado => "Texto riscado não é aceito.",
        MotivoDaRecusaDoTextoFormatado.TituloAcimaDoNivelQuatro => "Título de nível 5 ou 6 não é aceito; use até o nível 4.",
        MotivoDaRecusaDoTextoFormatado.LinkComDestinoNaoAceito => "Link só pode levar a endereço http, https ou mailto.",
        _ => MensagemDosDemaisMotivos(Motivo),
    };

    private static string MensagemDosDemaisMotivos(MotivoDaRecusaDoTextoFormatado motivo) => motivo switch
    {
        MotivoDaRecusaDoTextoFormatado.DestaqueDesconhecido => "Destaque fora do formato: use INFORMACAO, ERRO, ATENCAO ou SUCESSO, sozinho na primeira linha.",
        MotivoDaRecusaDoTextoFormatado.DestaqueForaDoNivelDeCima => "Destaque só pode ficar no nível de cima do texto, fora de lista, citação ou outro destaque.",
        MotivoDaRecusaDoTextoFormatado.CitacaoComum => "Citação não é aceita; use um dos destaques.",
        MotivoDaRecusaDoTextoFormatado.LinhaDeSeparacao => "Linha de separação não é aceita.",
        MotivoDaRecusaDoTextoFormatado.ListaAcimaDoNivelQuatro => "Lista com mais de 4 níveis não é aceita.",
        MotivoDaRecusaDoTextoFormatado.AninhamentoExcessivo => "Marcações aninhadas demais; simplifique o texto.",
        _ => throw new ArgumentOutOfRangeException(nameof(motivo)),
    };
}
