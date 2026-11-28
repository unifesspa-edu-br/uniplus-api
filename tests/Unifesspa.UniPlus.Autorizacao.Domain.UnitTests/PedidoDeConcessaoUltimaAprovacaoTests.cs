namespace Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Autorizacao.Domain.UnitTests.ApoioDoPedido;
using static Unifesspa.UniPlus.Autorizacao.Domain.UnitTests.PedidoDeConcessaoBuilder;

/// <summary>
/// A aprovação do gestor que a proteção de dados confere é a última registrada. Com o gestor aprovando de novo no mesmo
/// instante, a decisão ainda não gravada é a mais recente; a ordem gerada pelo banco é provada na integração.
/// </summary>
public sealed class PedidoDeConcessaoUltimaAprovacaoTests
{
    private static readonly PerfilAvaliado Ampliado = new([.. Sensivel.Permissoes, "selecao:inscricoes:exportar"], "SENSIVEL", true, null);

    [Fact(DisplayName = "A segunda aprovação do gestor, no mesmo instante da primeira, é a que a proteção de dados confere")]
    public void MesmoInstante_DecisaoNaoGravadaEAMaisRecente()
    {
        PedidoDeConcessao pedido = Pedido().Protegido().AguardandoGestor();
        pedido.Aprovar(Isabella.Identidade, Sensivel, Contexto, Agora);
        Codigos(pedido.Aprovar(Marlene.Identidade, Ampliado, Contexto, Agora)).Should().Equal(PedidoErrorCodes.PerfilAlterado);
        pedido.Aprovar(Diogo.Identidade, Ampliado, Contexto, Agora).IsSuccess.Should().BeTrue();

        pedido.Aprovar(Marlene.Identidade, Ampliado, Contexto, Agora).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Com o relógio que regride, a aprovação do gestor de maior instante continua sendo a última")]
    public void RelogioQueRegride_ValeOInstante()
    {
        PedidoDeConcessao pedido = Pedido().Protegido().AguardandoGestor();
        pedido.Aprovar(Isabella.Identidade, Sensivel, Contexto, Agora.AddMinutes(5));
        pedido.Aprovar(Marlene.Identidade, Ampliado, Contexto, Agora.AddMinutes(6));
        pedido.Aprovar(Diogo.Identidade, Ampliado, Contexto, Agora);

        Codigos(pedido.Aprovar(Marlene.Identidade, Ampliado, Contexto, Agora.AddMinutes(7))).Should().Equal(PedidoErrorCodes.PerfilAlterado);
    }
}
