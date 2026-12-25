namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

/// <summary>Uma resposta do Google que sabe dizer se trouxe o que o passo seguinte precisa.</summary>
internal interface IRespostaDoGoogle
{
    bool EstaCompleta { get; }
}
