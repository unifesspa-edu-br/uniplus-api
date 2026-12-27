namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

/// <summary>Identifica o resultado da chamada a publicar.</summary>
public interface IDadosDoResultadoDaChamada : IDadosDoAtoPublicado
{
    Guid ChamadaId { get; }
    Guid ProdutoId { get; }
}
