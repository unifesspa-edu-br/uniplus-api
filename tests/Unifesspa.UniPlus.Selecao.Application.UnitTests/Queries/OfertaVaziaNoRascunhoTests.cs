namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O dado de seleção cuja oferta é do processo e ainda está vazia não impede a pré-visualização nem o formulário do
/// rascunho: o seletor sai vazio, e quem recusa a oferta vazia é a conferência da publicação.
/// </summary>
public sealed class OfertaVaziaNoRascunhoTests
{
    private const string Dado = "CONDICAO_ATENDIMENTO";

    [Fact(DisplayName = "A pré-visualização de um processo cuja oferta de atendimento está vazia responde, sem recusar a oferta")]
    public async Task PreVisualizar_OfertaVazia_Responde()
    {
        ProcessoSeletivo processo = ProcessoComOfertaVazia();
        IProcessoSeletivoRepository repository = RepositorioDo(processo);

        Result<PreVisualizacaoDoProcessoDto> resultado = await PreVisualizarProcessoSeletivoQueryHandler.Handle(
            new PreVisualizarProcessoSeletivoQuery(processo.Id, new PreVisualizacaoDoProcessoInput(null, null, null, null)),
            repository, CatalogoComODado(), Substitute.For<Unifesspa.UniPlus.Configuracao.Contracts.IModalidadeReader>(), CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Formularios.SelectMany(static f => f.Itens).Should().ContainSingle(i => i.DadoCodigo == Dado);
    }

    [Fact(DisplayName = "O formulário do rascunho cuja oferta de atendimento está vazia sai com o seletor vazio")]
    public async Task FormularioDoRascunho_OfertaVazia_SaiComOSeletorVazio()
    {
        ProcessoSeletivo processo = ProcessoComOfertaVazia();

        Result<FormularioApresentadoDoProcessoDto> resultado = await ObterFormularioApresentadoDoRascunhoQueryHandler.Handle(
            new ObterFormularioApresentadoDoRascunhoQuery(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo()),
            RepositorioDo(processo), CatalogoComODado(), Substitute.For<Unifesspa.UniPlus.Configuracao.Contracts.IModalidadeReader>(), new ResolvedorFusoDeTeste(), CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Formulario.Coleta.Itens.Should().ContainSingle(c => c.DadoCodigo == Dado)
            .Which.ValoresSelecionaveis.Should().NotBeNull().And.BeEmpty();
    }

    private static ProcessoSeletivo ProcessoComOfertaVazia()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS Oferta vazia");
        processo.DefinirItens(
            [DadoColetadoDeTeste.Coletando(Dado, 0).ComRotulo("Condição de atendimento").DoTipo(TipoDeCampo.EscolhaMultipla).Construir()], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();

        return processo;
    }

    private static IProcessoSeletivoRepository RepositorioDo(ProcessoSeletivo processo)
    {
        IProcessoSeletivoRepository repository = Substitute.For<IProcessoSeletivoRepository>();
        repository.ObterComConfiguracaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);

        return repository;
    }

    private static IDadoCandidatoReader CatalogoComODado()
    {
        DadoCandidatoView dado = new(
            Id: Guid.CreateVersion7(), Codigo: Dado, Nome: Dado, Descricao: "Descrição do dado.", Dominio: CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), Origem: CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado),
            Cardinalidade: CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores), ValoresDominio: null, PontoResolucao: "INSCRICAO", Binding: $"CAMPO_FORMULARIO:{Dado}",
            ValoresDominioDeclarados: null, FonteValores: CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.OpcoesDoProcesso), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")),
            HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
        { Dependencias = [] };
        IDadoCandidatoReader catalogo = Substitute.For<IDadoCandidatoReader>();
        catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<DadoCandidatoView>)[dado]));

        return catalogo;
    }
}
