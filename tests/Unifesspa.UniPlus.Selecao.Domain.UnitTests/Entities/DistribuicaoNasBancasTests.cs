namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

public sealed class DistribuicaoNasBancasTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeclararDistribuicao_ValidaEAusente_AtualizaOuRemove(bool etapa)
    {
        (Func<decimal?, string?, Result> Declarar, Func<(int?, FormaDeAtribuicaoAosAvaliadores?)> Valores) banca = Criar(etapa);
        banca.Declarar(2, "MANUAL").IsSuccess.Should().BeTrue();
        banca.Valores().Should().Be((2, FormaDeAtribuicaoAosAvaliadores.Manual));
        banca.Declarar(null, null).IsSuccess.Should().BeTrue();
        banca.Valores().Should().Be((null, null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeclararDistribuicao_RecusasIndependentes_PreservaEstadoEOrdem(bool etapa)
    {
        (Func<decimal?, string?, Result> Declarar, Func<(int?, FormaDeAtribuicaoAosAvaliadores?)> Valores) banca = Criar(etapa);
        banca.Declarar(3, "AUTOMATICA").IsSuccess.Should().BeTrue();
        Result resultado = banca.Declarar(0, "DESCONHECIDA");
        resultado.Errors.Select(erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            ("limiteDeCadastrosPorAvaliador", BancaErrorCodes.LimiteDeCadastrosInvalido, "Informe um número de cadastros por avaliador maior que zero."),
            ("formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoInvalida, "Informe uma forma de atribuição conhecida."));
        banca.Valores().Should().Be((3, FormaDeAtribuicaoAosAvaliadores.Automatica));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeclararDistribuicao_UmaRecusa_PreservaEstado(bool etapa)
    {
        (Func<decimal?, string?, Result> Declarar, Func<(int?, FormaDeAtribuicaoAosAvaliadores?)> Valores) banca = Criar(etapa);
        banca.Declarar(3, "AUTOMATICA");
        banca.Declarar(-1, "MANUAL").Errors.Should().ContainSingle();
        banca.Declarar(4, "DESCONHECIDA").Errors.Should().ContainSingle();
        banca.Valores().Should().Be((3, FormaDeAtribuicaoAosAvaliadores.Automatica));
    }

    [Fact]
    public void Reconciliar_BancaDaEtapa_CopiaERemoveDistribuicao()
    {
        ChaveLocal chave = ChaveLocal.Criar("banca").Value;
        TipoDeBancaCopiado tipo = TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista);
        BancaDaEtapa viva = BancaDaEtapa.Criar(chave, tipo);
        BancaDaEtapa declarada = BancaDaEtapa.Criar(chave, tipo, idDaBancaQueSubstitui: viva.Id);
        declarada.DeclararDistribuicaoDosCadastros(2, "MANUAL");
        ReconciliacaoDasBancas.Reconciliar([viva], [declarada]);
        viva.LimiteDeCadastrosPorAvaliador.Should().Be(2);
        viva.FormaDeAtribuicaoAosAvaliadores.Should().Be(FormaDeAtribuicaoAosAvaliadores.Manual);
        ReconciliacaoDasBancas.Reconciliar([viva], [BancaDaEtapa.Criar(chave, tipo, idDaBancaQueSubstitui: viva.Id)]);
        viva.LimiteDeCadastrosPorAvaliador.Should().BeNull();
        viva.FormaDeAtribuicaoAosAvaliadores.Should().BeNull();
    }

    [Fact]
    public void Reconciliar_BancaRequerida_CopiaERemoveDistribuicao()
    {
        ChaveLocal chave = ChaveLocal.Criar("banca").Value;
        TipoDeBancaCopiado tipo = TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista);
        BancaRequerida viva = BancaRequerida.Criar(chave, tipo, []);
        BancaRequerida declarada = BancaRequerida.Criar(chave, tipo, [], idDaBancaQueSubstitui: viva.Id);
        declarada.DeclararDistribuicaoDosCadastros(2, "MANUAL");
        ReconciliacaoDasBancas.Reconciliar([viva], [declarada]);
        viva.LimiteDeCadastrosPorAvaliador.Should().Be(2);
        viva.FormaDeAtribuicaoAosAvaliadores.Should().Be(FormaDeAtribuicaoAosAvaliadores.Manual);
        ReconciliacaoDasBancas.Reconciliar([viva], [BancaRequerida.Criar(chave, tipo, [], idDaBancaQueSubstitui: viva.Id)]);
        viva.LimiteDeCadastrosPorAvaliador.Should().BeNull();
        viva.FormaDeAtribuicaoAosAvaliadores.Should().BeNull();
    }

    private static (Func<decimal?, string?, Result> Declarar, Func<(int?, FormaDeAtribuicaoAosAvaliadores?)> Valores) Criar(bool etapa)
    {
        ChaveLocal chave = ChaveLocal.Criar("banca").Value;
        TipoDeBancaCopiado tipo = TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista);
        if (etapa)
        {
            BancaDaEtapa banca = BancaDaEtapa.Criar(chave, tipo);
            return (banca.DeclararDistribuicaoDosCadastros, () => (banca.LimiteDeCadastrosPorAvaliador, banca.FormaDeAtribuicaoAosAvaliadores));
        }

        BancaRequerida requerida = BancaRequerida.Criar(chave, tipo, []);
        return (requerida.DeclararDistribuicaoDosCadastros, () => (requerida.LimiteDeCadastrosPorAvaliador, requerida.FormaDeAtribuicaoAosAvaliadores));
    }
}
