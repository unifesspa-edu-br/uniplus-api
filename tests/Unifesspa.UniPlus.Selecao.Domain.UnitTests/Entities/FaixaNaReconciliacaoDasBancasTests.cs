namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class FaixaNaReconciliacaoDasBancasTests
{
    private static readonly ChaveLocal Chave = ChaveLocal.Criar("banca").Value;
    private static readonly TipoDeBancaCopiado Tipo = TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista);

    [Fact]
    public void AssumirDeclaracao_BancaDaFase_CopiaFaixaEVice()
    {
        BancaRequerida original = BancaRequerida.Criar(Chave, Tipo, []);
        BancaRequerida declarada = BancaRequerida.Criar(Chave, Tipo, [], Regra(), original.Id);
        ReconciliacaoDasBancas.Reconciliar([original], [declarada]);
        Conferir(original.RegraDeDeliberacao!);
    }

    [Fact]
    public void AssumirDeclaracao_BancaDaEtapa_CopiaFaixaEVice()
    {
        BancaDaEtapa original = BancaDaEtapa.Criar(Chave, Tipo);
        BancaDaEtapa declarada = BancaDaEtapa.Criar(Chave, Tipo, Regra(), original.Id);
        ReconciliacaoDasBancas.Reconciliar([original], [declarada]);
        Conferir(original.RegraDeDeliberacao!);
    }

    private static RegraDeDeliberacao Regra()
    {
        Result<RegraDeDeliberacao> resultado = RegraDeDeliberacao.Criar(
            new(ModoDeDeliberacao.AtoIndividual.Codigo(), null, 0, new(null, null, null, null, null), new(1, 2), false));
        resultado.IsSuccess.Should().BeTrue();
        return resultado.Value!;
    }

    private static void Conferir(RegraDeDeliberacao regra)
    {
        regra.FaixaDeIntegrantes.Should().Be(new FaixaDeIntegrantes(1, 2));
        regra.TemVicePresidente.Should().BeFalse();
    }
}
