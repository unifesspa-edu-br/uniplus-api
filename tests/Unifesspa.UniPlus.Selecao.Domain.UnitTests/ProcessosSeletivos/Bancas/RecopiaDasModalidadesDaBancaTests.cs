namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

/// <summary>Ao congelar, a origem de cada modalidade da banca é recopiada do cadastro vivo; a de código que o cadastro perdeu fica como está.</summary>
public sealed class RecopiaDasModalidadesDaBancaTests
{
    private static ModalidadeDaConvocacaoCopiada Copia(string codigo) => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7());

    private static IdentidadeDaBanca Banca(params string[] modalidades)
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(
            ChaveLocal.Criar("banca").Value,
            TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Heteroidentificacao, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: false),
            BancasDeTeste.Regra());
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(banca);
        if (modalidades.Length > 0) identidade.ConciliarDeclaracao(new(banca.Chave, [.. modalidades.Select(Copia)], []));
        return identidade;
    }

    [Fact(DisplayName = "A posição pertence à lista de cada banca e acompanha a reordenação")]
    public void ModalidadesCompartilhadas_PreservamPosicaoDeCadaBanca()
    {
        IdentidadeDaBanca primeira = Banca();
        IdentidadeDaBanca segunda = Banca();
        ModalidadeDaConvocacaoCopiada ampla = Copia("AC");
        ModalidadeDaConvocacaoCopiada cotas = Copia("AC_PCD");
        primeira.ConciliarDeclaracao(new(primeira.Chave, [ampla, cotas], []));
        segunda.ConciliarDeclaracao(new(segunda.Chave, [cotas, ampla], []));

        primeira.ModalidadesDaConvocacao.Select(static modalidade => modalidade.Posicao).Should().Equal(1, 2);
        segunda.ModalidadesDaConvocacao.Select(static modalidade => modalidade.Posicao).Should().Equal(1, 2);
        primeira.ConciliarDeclaracao(new(primeira.Chave, [cotas, ampla], []));
        primeira.ModalidadesDaConvocacao.Select(static modalidade => modalidade.Codigo).Should().Equal("AC_PCD", "AC");
        primeira.ModalidadesDaConvocacao.Select(static modalidade => modalidade.Posicao).Should().Equal(1, 2);
    }

    [Fact(DisplayName = "A recópia atualiza a identidade sem alterar a declaração")]
    public void Recopia_AtualizaAIdentidadeDaBanca()
    {
        IdentidadeDaBanca identidade = Banca("AC");
        ModalidadeDaConvocacaoCopiada viva = Copia("AC");

        CopiasVivasDoCronograma.Aplicar([], [], [identidade], CopiasDoCongelamentoCom(viva));

        identidade.ModalidadesDaConvocacao.Single().OrigemId.Should().Be(viva.OrigemId);
    }

    private static CopiasDoCongelamento CopiasDoCongelamentoCom(ModalidadeDaConvocacaoCopiada viva) => new(
        new Dictionary<string, CopiaDoItemNoCatalogo>(), new HashSet<string>(), new Dictionary<Guid, UnidadeResponsavelSnapshot>(),
        new ProtecaoVigenteDasExigencias(new Dictionary<string, ClassificacaoDeProtecao>(), new Dictionary<Guid, ProtecaoDoDocumento>(),
            new HashSet<string>(), new HashSet<Guid>()), MunicipiosConferidosNoGeo.Nenhum, new Dictionary<Guid, PadraoDeArquivoDoTipo>())
    { ModalidadesVivas = new Dictionary<string, ModalidadeDaConvocacaoCopiada> { [viva.Codigo] = viva } };

    [Fact(DisplayName = "A modalidade renomeada no cadastro, com outra origem, traz a origem atual para a banca da etapa")]
    public void Renomeada_TrazAOrigemAtual()
    {
        IdentidadeDaBanca banca = Banca("AC");
        ModalidadeDaConvocacaoCopiada viva = Copia("AC");

        banca.RecopiarModalidades(new Dictionary<string, ModalidadeDaConvocacaoCopiada> { ["AC"] = viva });

        banca.ModalidadesDaConvocacao.Single().OrigemId.Should().Be(viva.OrigemId);
    }

    [Fact(DisplayName = "A modalidade que o cadastro desativou continua com a origem que tinha, e a vizinha é recopiada")]
    public void Desativada_FicaComoEsta()
    {
        IdentidadeDaBanca banca = Banca("AC", "AC_PCD");
        Guid origemDoAc = banca.ModalidadesDaConvocacao.Single(static m => m.Codigo == "AC").OrigemId;
        ModalidadeDaConvocacaoCopiada acPcdVivo = Copia("AC_PCD");

        banca.RecopiarModalidades(new Dictionary<string, ModalidadeDaConvocacaoCopiada> { ["AC_PCD"] = acPcdVivo });

        banca.ModalidadesDaConvocacao.Single(static m => m.Codigo == "AC").OrigemId.Should().Be(origemDoAc);
        banca.ModalidadesDaConvocacao.Single(static m => m.Codigo == "AC_PCD").OrigemId.Should().Be(acPcdVivo.OrigemId);
    }

    [Fact(DisplayName = "A banca que não declarou o filtro não ganha modalidade ao recopiar")]
    public void SemFiltro_NaoGanhaModalidade()
    {
        IdentidadeDaBanca banca = Banca();
        banca.RecopiarModalidades(new Dictionary<string, ModalidadeDaConvocacaoCopiada> { ["AC"] = Copia("AC") });

        banca.ModalidadesDaConvocacao.Should().BeEmpty();
    }
}
