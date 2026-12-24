namespace Unifesspa.UniPlus.Ingresso.Application.UnitTests;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A decisão por classe de dado que o acesso na fase devolve, montada com a permissão que a porta de produção pede.</summary>
internal static class PermissoesDeDadoDeTeste
{
    /// <summary>Permite ver o dado das classes informadas; sem classe alguma, nenhuma.</summary>
    public static void Permitindo(this IAcessoNaFaseDoProcesso acessos, params ClassificacaoDeProtecao[] classes)
    {
        PortaDosDadosDosConvocados porta = new();
        DecisoesDaProjecao decisoes = new(classes.ToDictionary(
            classe => (NaturezaDoItem.Dado, classe),
            classe => DecisaoDeAcessoDeTeste.Permitida(porta.Requisito(NaturezaDoItem.Dado, classe)!)));
        acessos.DecidirClassesAsync(default!, default!, default, default, default).ReturnsForAnyArgs(decisoes);
    }
}
