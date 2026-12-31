namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Informa se a integração que cria as salas está ligada.</summary>
public interface IIntegracaoDasSalas
{
    bool Ligada { get; }
}
