namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Application.Queries.Vocabularios;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

public sealed class VocabulariosDosEixosDoDadoTests
{
    [Fact]
    public void Handle_OrigensDado_DevolveParesNaOrdemDeclarada()
    {
        IReadOnlyList<CodigoComRotulo<OrigemDado>> itens = ListarOrigensDadoQueryHandler.Handle(new ListarOrigensDadoQuery());
        itens.Should().Equal(
            CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado),
            CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado),
            CodigoComRotulo<OrigemDado>.De(OrigemDado.Integracao));
    }

    [Fact]
    public void Handle_FontesValoresDado_DevolveParesNaOrdemDeclarada()
    {
        IReadOnlyList<CodigoComRotulo<FonteValoresDado>> itens = ListarFontesValoresDadoQueryHandler.Handle(new ListarFontesValoresDadoQuery());
        itens.Should().Equal(
            CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Catalogo),
            CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.OpcoesDoProcesso),
            CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Modalidade),
            CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.MunicipiosDoFada),
            CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.UnidadesFederativas),
            CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Municipios),
            CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.TiposDeDeficiencia),
            CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.MunicipiosProvaPresencial));
    }

    [Fact]
    public void Handle_FormatosTexto_DevolveParesNaOrdemDeclarada()
    {
        IReadOnlyList<CodigoComRotulo<FormatoTexto>> itens = ListarFormatosTextoQueryHandler.Handle(new ListarFormatosTextoQuery());
        itens.Should().Equal(
            CodigoComRotulo<FormatoTexto>.De(FormatoTexto.Livre),
            CodigoComRotulo<FormatoTexto>.De(FormatoTexto.Cpf),
            CodigoComRotulo<FormatoTexto>.De(FormatoTexto.Email),
            CodigoComRotulo<FormatoTexto>.De(FormatoTexto.Telefone),
            CodigoComRotulo<FormatoTexto>.De(FormatoTexto.Cep),
            CodigoComRotulo<FormatoTexto>.De(FormatoTexto.NomePessoa));
    }

    [Fact]
    public void Handle_EscoposDado_DevolveParesNaOrdemDeclarada()
    {
        IReadOnlyList<CodigoComRotulo<EscopoDado>> itens = ListarEscoposDadoQueryHandler.Handle(new ListarEscoposDadoQuery());
        itens.Should().Equal(
            CodigoComRotulo<EscopoDado>.De(EscopoDado.Candidato),
            CodigoComRotulo<EscopoDado>.De(EscopoDado.MembroGrupo));
    }

    [Fact]
    public void Handle_ComponentesDeExibicao_DevolveParesNaOrdemDeclarada()
    {
        IReadOnlyList<CodigoComRotulo<ComponenteDeExibicao>> itens = ListarComponentesDeExibicaoQueryHandler.Handle(new ListarComponentesDeExibicaoQuery());
        itens.Should().Equal(
            CodigoComRotulo<ComponenteDeExibicao>.De(ComponenteDeExibicao.Moeda),
            CodigoComRotulo<ComponenteDeExibicao>.De(ComponenteDeExibicao.Situacao));
    }

    [Fact]
    public void Handle_HipotesesLegaisTratamento_DevolveParesNaOrdemDeclarada()
    {
        IReadOnlyList<CodigoComRotulo<HipoteseLegalTratamento>> itens = ListarHipotesesLegaisTratamentoQueryHandler.Handle(new ListarHipotesesLegaisTratamentoQuery());
        itens.Should().Equal(
            CodigoComRotulo<HipoteseLegalTratamento>.De(HipoteseLegalTratamento.Consentimento),
            CodigoComRotulo<HipoteseLegalTratamento>.De(HipoteseLegalTratamento.CumprimentoObrigacaoLegal),
            CodigoComRotulo<HipoteseLegalTratamento>.De(HipoteseLegalTratamento.ExecucaoPoliticasPublicas),
            CodigoComRotulo<HipoteseLegalTratamento>.De(HipoteseLegalTratamento.EstudosPorOrgaoDePesquisa),
            CodigoComRotulo<HipoteseLegalTratamento>.De(HipoteseLegalTratamento.ExecucaoContrato),
            CodigoComRotulo<HipoteseLegalTratamento>.De(HipoteseLegalTratamento.ExercicioRegularDeDireitos),
            CodigoComRotulo<HipoteseLegalTratamento>.De(HipoteseLegalTratamento.ProtecaoDaVida),
            CodigoComRotulo<HipoteseLegalTratamento>.De(HipoteseLegalTratamento.TutelaDaSaude),
            CodigoComRotulo<HipoteseLegalTratamento>.De(HipoteseLegalTratamento.InteresseLegitimo),
            CodigoComRotulo<HipoteseLegalTratamento>.De(HipoteseLegalTratamento.ProtecaoDoCredito),
            CodigoComRotulo<HipoteseLegalTratamento>.De(HipoteseLegalTratamento.PrevencaoAFraude));
    }
}
