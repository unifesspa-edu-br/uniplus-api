namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Sementes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>O dado do vínculo ativo de graduação, o único do catálogo que vem de integração com outro sistema.</summary>
public sealed class VinculoComAUnifesspaNoCatalogoTests
{
    private const string Codigo = "VINCULO_ATIVO_GRADUACAO_UNIFESSPA";

    private static DadoCandidatoSeedItem Item => DadoCandidatoSeed.Itens.Single(static dado => dado.Codigo == Codigo);

    [Fact(DisplayName = "O vínculo ativo vem de integração, responde sim ou não e fica conhecido na habilitação")]
    public void Item_DizDeOndeVemEQuandoFicaConhecido()
    {
        Item.Should().BeEquivalentTo(new
        {
            Nome = "Vínculo ativo de graduação na Unifesspa",
            Dominio = TipoDoDado.SimOuNao,
            Origem = OrigemDado.Integracao,
            Cardinalidade = QuantidadeDeValores.ValorUnico,
            PontoResolucao = "HABILITACAO",
            Binding = $"INTEGRACAO:{Codigo}",
            Escopo = EscopoDado.Candidato,
        });
        Item.FonteValores.Should().BeNull();
        Item.Formato.Should().BeNull();
    }

    [Fact(DisplayName = "A proteção proposta para o vínculo ativo é a que o Representante do controlador vai avaliar")]
    public void Item_TrazAProtecaoProposta()
    {
        Item.ClassificacaoProtecao.Should().Be(ClassificacaoDeProtecao.Pessoal);
        Item.FinalidadeTratamento.Should().Be("Verificar o vínculo ativo de graduação que o edital manda cancelar");
        Item.HipoteseLegal.Should().Be(HipoteseLegalTratamento.CumprimentoObrigacaoLegal);
    }

    [Fact(DisplayName = "O vínculo ativo cumpre as regras do cadastro de dados e nasce sem a proteção aprovada")]
    public void Criar_ComADefinicaoDaSemente_AceitaSemAprovacao()
    {
        Result<DadoCandidato> dado = CriacaoDoDado.Criar(
            new DescritivoDoDado(Item.Codigo, Item.Nome, Item.Descricao), Item.Origem, Item.Binding,
            new DefinicaoDoDado(Item.Dominio, Item.Cardinalidade, Item.FonteValores, Item.Formato, Item.PontoResolucao,
                Item.Escopo, Item.ClassificacaoProtecao, Item.FinalidadeTratamento, Item.HipoteseLegal), sistema: true);

        dado.Errors.Should().BeEmpty();
        dado.Value!.Aprovacao.Situacao.Should().Be(SituacaoDaAprovacao.Pendente);
    }

    [Fact(DisplayName = "Nenhum outro dado semeado vem de integração")]
    public void Itens_SoOVinculoAtivoVemDeIntegracao() =>
        DadoCandidatoSeed.Itens.Where(static dado => dado.Origem == OrigemDado.Integracao).Select(static dado => dado.Codigo).Should().Equal(Codigo);
}
