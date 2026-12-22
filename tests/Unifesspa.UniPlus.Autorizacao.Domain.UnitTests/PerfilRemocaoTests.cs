namespace Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Apoio;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

public sealed class PerfilRemocaoTests
{
    private const string Consultar = "selecao:processos:consultar";
    private const string Publicar = "selecao:processos:publicar";
    private const string Exportar = "selecao:processos:exportar";
    private const string Descricao = "Descrição válida.";
    private const string Motivo = "Permissão concedida por engano.";

    private static readonly DateTimeOffset Agora = PerfisDeTeste.Instante;

    private readonly CatalogoMutavelDeTeste _catalogo = new();

    [Fact(DisplayName = "A remoção vale na hora: a vigente se encerra e a versão de remoção abre sem aprovação")]
    public void Remover_ValeNaHora()
    {
        Perfil perfil = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar, Publicar], _catalogo);
        VersaoDoPerfil anterior = perfil.VersaoVigente!;

        DesfechoDaVersao desfecho = ProposicaoDaVersao.Remover(perfil, Pedido([Publicar]), _catalogo);

        desfecho.Concluida.Should().BeTrue();
        desfecho.Troca!.Removidas.Should().Equal(Publicar);
        anterior.Situacao.Should().Be(SituacaoDaVersao.Encerrada);
        perfil.ComposicaoEmVigor.Should().Equal(Consultar);
        perfil.Vigencias.Count(v => v.Aberta).Should().Be(1);
    }

    [Fact(DisplayName = "A versão de remoção guarda o motivo, a categoria e o alcance e o protocolo da anterior")]
    public void Remover_VersaoDeRemocaoGuardaOAto()
    {
        Perfil perfil = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar, Publicar], _catalogo);
        VersaoDoPerfil anterior = perfil.VersaoVigente!;

        ProposicaoDaVersao.Remover(perfil, Pedido([Publicar]), _catalogo);

        VersaoDoPerfil remocao = perfil.VersaoVigente!;
        remocao.Origem.Should().Be(OrigemDaVersao.Remocao);
        remocao.Numero.Should().Be(2);
        remocao.MotivoDaRemocao.Should().Be(Motivo);
        remocao.CategoriaDaRemocao.Should().Be(CategoriaDaRemocao.Incidente);
        remocao.Codigos().Should().Equal(Consultar);
        remocao.Alcance.Should().Be(anterior.Alcance);
        remocao.Protocolo.Should().Be(anterior.Protocolo);
    }

    [Fact(DisplayName = "A remoção total é admitida e preserva o alcance de unidade e o institucional")]
    public void Remover_Tudo_PreservaOAlcance()
    {
        Perfil institucional = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar], _catalogo);
        Perfil deUnidade = PerfisDeTeste.Vigente("Operador", Descricao, ["unidade:inscricoes:operar"], _catalogo);

        ProposicaoDaVersao.Remover(institucional, Pedido([Consultar]), _catalogo).Concluida.Should().BeTrue();
        ProposicaoDaVersao.Remover(deUnidade, Pedido(["unidade:inscricoes:operar"]), _catalogo).Concluida.Should().BeTrue();

        institucional.ComposicaoEmVigor.Should().BeEmpty();
        institucional.VersaoVigente!.Alcance.Should().Be(TipoDeEscopo.Instituicao);
        deUnidade.VersaoVigente!.Alcance.Should().Be(TipoDeEscopo.Unidade);
    }

    [Fact(DisplayName = "O documento da remoção aponta direto para o da versão que o instituiu, depois de duas remoções")]
    public void Remover_DuasVezes_ApontaParaOMesmoDocumento()
    {
        Perfil perfil = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar, Publicar, Exportar], _catalogo);
        VersaoDoPerfil instituidora = perfil.VersaoVigente!;

        ProposicaoDaVersao.Remover(perfil, Pedido([Exportar]), _catalogo).Concluida.Should().BeTrue();
        ProposicaoDaVersao.Remover(perfil, Pedido([Publicar]), _catalogo).Concluida.Should().BeTrue();

        VersaoDoPerfil segunda = perfil.VersaoVigente!;
        segunda.Numero.Should().Be(3);
        segunda.VersaoDoDocumento.Should().Be(instituidora.Id);
        DocumentosDoPerfil.De(perfil, segunda).Should().BeSameAs(instituidora.Documento);
    }

    [Fact(DisplayName = "A remoção cancela por contenção a pendente que ainda vale")]
    public void Remover_ComPendente_CancelaPorContencao()
    {
        Perfil perfil = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar, Publicar], _catalogo);
        VersaoDoPerfil pendente = PerfisDeTeste.Garantir(PerfisDeTeste.CriarVersao(
            perfil, PerfisDeTeste.Conteudo("Analista", Descricao, [Consultar, Publicar, Exportar], _catalogo), PerfisDeTeste.SemContexto, PerfisDeTeste.AutoriaDoAutor, Agora, _catalogo));

        DesfechoDaVersao desfecho = ProposicaoDaVersao.Remover(perfil, Pedido([Publicar], Agora.AddDays(3)), _catalogo);

        desfecho.Cancelada.Should().BeSameAs(pendente);
        pendente.Situacao.Should().Be(SituacaoDaVersao.Cancelada);
        pendente.FormaDoCancelamento.Should().Be(FormaDoCancelamento.Contencao);
        pendente.MotivoDoCancelamento.Should().BeNull();
        perfil.VersaoPendente.Should().BeNull();
    }

    [Fact(DisplayName = "No prazo exato a pendente expira em vez de ser cancelada e não há aviso de contenção")]
    public void Remover_PendenteNoPrazoExato_Expira()
    {
        Perfil perfil = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar, Publicar], _catalogo);
        VersaoDoPerfil pendente = PerfisDeTeste.Garantir(PerfisDeTeste.CriarVersao(
            perfil, PerfisDeTeste.Conteudo("Analista", Descricao, [Consultar, Publicar, Exportar], _catalogo), PerfisDeTeste.SemContexto, PerfisDeTeste.AutoriaDoAutor, Agora, _catalogo));

        DesfechoDaVersao desfecho = ProposicaoDaVersao.Remover(perfil, Pedido([Publicar], Agora.AddDays(VersaoDoPerfil.PrazoDaAprovacaoEmDias)), _catalogo);

        desfecho.Cancelada.Should().BeNull();
        pendente.Situacao.Should().Be(SituacaoDaVersao.Expirada);
    }

    [Fact(DisplayName = "As recusas da remoção seguem a ordem: governança, perfil inativo, sem vigente, permissões e motivo")]
    public void Remover_Recusas()
    {
        Perfil governanca = Perfil.DaCargaInicial(TipoDeGovernanca.GestorDeAcessos);
        Perfil inativo = PerfisDeTeste.Vigente("Inativo", Descricao, [Consultar], _catalogo);
        PerfisDeTeste.Desativar(inativo, _catalogo);
        Perfil semVigente = PerfisDeTeste.Pendente("Pendente", Descricao, [Consultar], _catalogo);
        Perfil vigente = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar], _catalogo);

        ProposicaoDaVersao.Remover(governanca, Pedido([Consultar]), _catalogo).Erro!.Code.Should().Be(PerfilErrorCodes.GovernancaImutavel);
        ProposicaoDaVersao.Remover(inativo, Pedido([Consultar]), _catalogo).Erro!.Code.Should().Be(PerfilErrorCodes.Inativo);
        ProposicaoDaVersao.Remover(semVigente, Pedido([Consultar]), _catalogo).Erro!.Code.Should().Be(PerfilErrorCodes.SemVersaoEmVigor);
        ProposicaoDaVersao.Remover(vigente, Pedido([]), _catalogo).Erro!.Code.Should().Be(PerfilErrorCodes.RemocaoInvalida);
        ProposicaoDaVersao.Remover(vigente, Pedido([Exportar]), _catalogo).Erro!.Code.Should().Be(PerfilErrorCodes.RemocaoInvalida);
        ProposicaoDaVersao.Remover(vigente, Pedido([Consultar], motivo: null), _catalogo).Erro!.Code.Should().Be(PerfilErrorCodes.MotivoInvalido);
        vigente.VersaoVigente!.Numero.Should().Be(1);
    }

    [Theory(DisplayName = "A remoção confere o limite do motivo em runas")]
    [InlineData(500, "a", true)]
    [InlineData(501, "a", false)]
    [InlineData(500, "😀", true)]
    [InlineData(501, "😀", false)]
    public void Remover_MotivoNoLimite_Valida(int tamanho, string caractere, bool aceita)
    {
        Perfil perfil = PerfisDeTeste.Vigente("Analista", Descricao, [Consultar, Publicar], _catalogo);
        string motivo = string.Concat(Enumerable.Repeat(caractere, tamanho));

        DesfechoDaVersao resultado = ProposicaoDaVersao.Remover(perfil, Pedido([Publicar], motivo: motivo), _catalogo);

        resultado.Concluida.Should().Be(aceita);
        if (aceita)
        {
            perfil.VersaoVigente!.MotivoDaRemocao.Should().Be(motivo);
        }
    }

    private static PedidoDeRemocao Pedido(string[] codigos, DateTimeOffset? instante = null, string? motivo = Motivo) =>
        new(codigos, MotivoInformado.Normalizar(motivo), CategoriaDaRemocao.Incidente, PerfisDeTeste.AutoriaDoGestor, instante ?? Agora);
}
