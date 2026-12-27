namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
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
        (Func<decimal?, string?, string, Result> Declarar, Func<(int?, FormaDeAtribuicaoAosAvaliadores?)> Valores) banca = Criar(etapa);
        banca.Declarar(2, "MANUAL", "Entrevista 1").IsSuccess.Should().BeTrue();
        banca.Valores().Should().Be((2, FormaDeAtribuicaoAosAvaliadores.Manual));
        banca.Declarar(null, null, "Entrevista 1").IsSuccess.Should().BeTrue();
        banca.Valores().Should().Be((null, null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeclararDistribuicao_RecusasIndependentes_PreservaEstadoEOrdem(bool etapa)
    {
        (Func<decimal?, string?, string, Result> Declarar, Func<(int?, FormaDeAtribuicaoAosAvaliadores?)> Valores) banca = Criar(etapa);
        banca.Declarar(3, "AUTOMATICA", "Entrevista 1").IsSuccess.Should().BeTrue();
        Result resultado = banca.Declarar(0, "DESCONHECIDA", "Entrevista 1");
        resultado.Errors.Select(erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            ("limiteDeCadastrosPorAvaliador", BancaErrorCodes.LimiteDeCadastrosInvalido, "O limite de cadastros \"0\" informado na banca \"Entrevista 1\" não é aceito. Informe um número inteiro maior que zero."),
            ("formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoInvalida, "A forma de atribuição \"DESCONHECIDA\" informada na banca \"Entrevista 1\" não é aceita. Use automática, manual ou escolha pelo avaliador."));
        banca.Valores().Should().Be((3, FormaDeAtribuicaoAosAvaliadores.Automatica));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeclararDistribuicao_UmaRecusa_PreservaEstado(bool etapa)
    {
        (Func<decimal?, string?, string, Result> Declarar, Func<(int?, FormaDeAtribuicaoAosAvaliadores?)> Valores) banca = Criar(etapa);
        banca.Declarar(3, "AUTOMATICA", "Entrevista 1");
        banca.Declarar(-1, "MANUAL", "Entrevista 1").Errors.Should().ContainSingle();
        banca.Declarar(4, "DESCONHECIDA", "Entrevista 1").Errors.Should().ContainSingle();
        banca.Valores().Should().Be((3, FormaDeAtribuicaoAosAvaliadores.Automatica));
    }

    [Fact]
    public void Reconciliar_BancaDaEtapa_CopiaERemoveDistribuicao()
    {
        ChaveLocal chave = ChaveLocal.Criar("banca").Value;
        TipoDeBancaCopiado tipo = TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista);
        BancaDaEtapa viva = BancaDaEtapa.Criar(chave, tipo);
        BancaDaEtapa declarada = BancaDaEtapa.Criar(chave, tipo, idDaBancaQueSubstitui: viva.Id);
        declarada.DeclararDistribuicaoDosCadastros(2, "MANUAL", "Entrevista 1");
        ReconciliacaoDasBancas.Reconciliar([viva], [declarada]);
        viva.Distribuicao.LimiteDeCadastrosPorAvaliador.Should().Be(2);
        viva.Distribuicao.FormaDeAtribuicaoAosAvaliadores.Should().Be(FormaDeAtribuicaoAosAvaliadores.Manual);
        ReconciliacaoDasBancas.Reconciliar([viva], [BancaDaEtapa.Criar(chave, tipo, idDaBancaQueSubstitui: viva.Id)]);
        viva.Distribuicao.LimiteDeCadastrosPorAvaliador.Should().BeNull();
        viva.Distribuicao.FormaDeAtribuicaoAosAvaliadores.Should().BeNull();
    }

    [Fact]
    public void Reconciliar_BancaRequerida_CopiaERemoveDistribuicao()
    {
        ChaveLocal chave = ChaveLocal.Criar("banca").Value;
        TipoDeBancaCopiado tipo = TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista);
        BancaRequerida viva = BancaRequerida.Criar(chave, tipo, []);
        BancaRequerida declarada = BancaRequerida.Criar(chave, tipo, [], idDaBancaQueSubstitui: viva.Id);
        declarada.DeclararDistribuicaoDosCadastros(2, "MANUAL", "Entrevista 1");
        ReconciliacaoDasBancas.Reconciliar([viva], [declarada]);
        viva.Distribuicao.LimiteDeCadastrosPorAvaliador.Should().Be(2);
        viva.Distribuicao.FormaDeAtribuicaoAosAvaliadores.Should().Be(FormaDeAtribuicaoAosAvaliadores.Manual);
        ReconciliacaoDasBancas.Reconciliar([viva], [BancaRequerida.Criar(chave, tipo, [], idDaBancaQueSubstitui: viva.Id)]);
        viva.Distribuicao.LimiteDeCadastrosPorAvaliador.Should().BeNull();
        viva.Distribuicao.FormaDeAtribuicaoAosAvaliadores.Should().BeNull();
    }

    private static (Func<decimal?, string?, string, Result> Declarar, Func<(int?, FormaDeAtribuicaoAosAvaliadores?)> Valores) Criar(bool etapa)
    {
        ChaveLocal chave = ChaveLocal.Criar("banca").Value;
        TipoDeBancaCopiado tipo = TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista);
        if (etapa)
        {
            BancaDaEtapa banca = BancaDaEtapa.Criar(chave, tipo);
            return ((limite, forma, nome) => banca.DeclararDistribuicaoDosCadastros(limite, forma, nome), () => (banca.Distribuicao.LimiteDeCadastrosPorAvaliador, banca.Distribuicao.FormaDeAtribuicaoAosAvaliadores));
        }

        BancaRequerida requerida = BancaRequerida.Criar(chave, tipo, []);
        return ((limite, forma, nome) => requerida.DeclararDistribuicaoDosCadastros(limite, forma, nome), () => (requerida.Distribuicao.LimiteDeCadastrosPorAvaliador, requerida.Distribuicao.FormaDeAtribuicaoAosAvaliadores));
    }
}
