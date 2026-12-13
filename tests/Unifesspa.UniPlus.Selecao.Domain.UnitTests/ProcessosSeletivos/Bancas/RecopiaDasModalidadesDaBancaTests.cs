namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

/// <summary>Ao congelar, a origem de cada modalidade da banca é recopiada do cadastro vivo; a de código que o cadastro perdeu fica como está.</summary>
public sealed class RecopiaDasModalidadesDaBancaTests
{
    private static ModalidadeDaConvocacaoCopiada Copia(string codigo) => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7());

    private static BancaDaEtapa Banca(params string[] modalidades)
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(
            ChaveLocal.Criar("banca").Value,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Heteroidentificacao, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: false),
            BancasDeTeste.Regra());
        banca.DeclararModalidades([.. modalidades.Select(Copia)]);

        return banca;
    }

    [Fact(DisplayName = "A modalidade renomeada no cadastro, com outra origem, traz a origem atual para a banca da etapa")]
    public void Renomeada_TrazAOrigemAtual()
    {
        BancaDaEtapa banca = Banca("AC");
        ModalidadeDaConvocacaoCopiada viva = Copia("AC");

        banca.RecopiarModalidades(new Dictionary<string, ModalidadeDaConvocacaoCopiada> { ["AC"] = viva });

        banca.ModalidadesDaConvocacao.Single().OrigemId.Should().Be(viva.OrigemId);
    }

    [Fact(DisplayName = "A modalidade que o cadastro desativou continua com a origem que tinha, e a vizinha é recopiada")]
    public void Desativada_FicaComoEsta()
    {
        BancaDaEtapa banca = Banca("AC", "AC_PCD");
        Guid origemDoAc = banca.ModalidadesDaConvocacao.Single(static m => m.Codigo == "AC").OrigemId;
        ModalidadeDaConvocacaoCopiada acPcdVivo = Copia("AC_PCD");

        banca.RecopiarModalidades(new Dictionary<string, ModalidadeDaConvocacaoCopiada> { ["AC_PCD"] = acPcdVivo });

        banca.ModalidadesDaConvocacao.Single(static m => m.Codigo == "AC").OrigemId.Should().Be(origemDoAc);
        banca.ModalidadesDaConvocacao.Single(static m => m.Codigo == "AC_PCD").OrigemId.Should().Be(acPcdVivo.OrigemId);
    }

    [Fact(DisplayName = "A banca que não declarou o filtro não ganha modalidade ao recopiar")]
    public void SemFiltro_NaoGanhaModalidade()
    {
        BancaDaEtapa banca = Banca();
        banca.RecopiarModalidades(new Dictionary<string, ModalidadeDaConvocacaoCopiada> { ["AC"] = Copia("AC") });

        banca.ModalidadesDaConvocacao.Should().BeEmpty();
    }
}
