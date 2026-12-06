namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Apoio dos testes do <see cref="DefinirRegrasDerivacaoCommandHandler"/>: o vocabulário de dados, os processos em
/// rascunho e a montagem das entradas e do handler.
/// </summary>
internal static class ApoioDaDefinicaoDasRegrasDeDerivacao
{
    internal const string Derivado = "REGIME_DE_VAGA";

    internal const string HashFixo = "ab01234567ab01234567ab01234567ab01234567ab01234567ab01234567ab01";

    internal sealed record Mocks(
        IProcessoSeletivoRepository Repository,
        IDadoCandidatoReader DadoCandidatoReader,
        IUnitOfWork UnitOfWork);

    internal static Mocks NovosMocks(ProcessoSeletivo? processo, Guid processoId)
    {
        IProcessoSeletivoRepository repository = Substitute.For<IProcessoSeletivoRepository>();
        repository.ObterParaMutacaoAsync(processoId, Arg.Any<CancellationToken>()).Returns(processo);

        Mocks mocks = new(repository, Substitute.For<IDadoCandidatoReader>(), Substitute.For<IUnitOfWork>());
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(VocabularioSeed()));
        return mocks;
    }

    internal static Task<Result> HandleAsync(Mocks mocks, DefinirRegrasDerivacaoCommand command) =>
        DefinirRegrasDerivacaoCommandHandler.Handle(
            command, mocks.Repository, mocks.DadoCandidatoReader, Substitute.For<Unifesspa.UniPlus.Configuracao.Contracts.IModalidadeReader>(), mocks.UnitOfWork, CancellationToken.None);

    internal static IReadOnlyList<DadoCandidatoView> VocabularioSeed() =>
    [
        new(Guid.CreateVersion7(), "COR_RACA", "Cor ou raça", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
            ["BRANCA", "PRETA", "PARDA", "AMARELA", "INDIGENA", "NAO_INFORMADO"], "INSCRICAO", "CAMPO_FORMULARIO:COR_RACA", null, CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Catalogo), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true) { Dependencias = [] },
        new(Guid.CreateVersion7(), "BAIXA_RENDA", "Baixa renda", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
            null, "INSCRICAO", "CAMPO_FORMULARIO:BAIXA_RENDA", null, null, Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true) { Dependencias = [] },
        new(Guid.CreateVersion7(), OrigemEscolar.DadoEgresso, "Egresso de escola pública", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
            null, "INSCRICAO", $"REGRA_DE_CALCULO:{OrigemEscolar.DadoEgresso}", null, null, Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true) { Dependencias = [] },
        new(Guid.CreateVersion7(), Derivado, "Regime de vaga", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores),
            ["AC", "AC_PCD"], "INSCRICAO", $"REGRA_DE_CALCULO:{Derivado}",
            [new DadoValorDominioViewItem("AC", "Ampla", 0, true), new DadoValorDominioViewItem("AC_PCD", "Reserva", 1, true)],
            CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Catalogo), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true) { Dependencias = [] },
    ];

    internal static ProcessoSeletivo ProcessoBase() =>
        ProcessoSeletivo.Criar("PS Regras", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(), Unifesspa.UniPlus.Selecao.Domain.ValueObjects.UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    /// <summary>Processo em rascunho que oferta a modalidade AC e coleta COR_RACA — o mínimo para uma derivação válida.</summary>
    internal static ProcessoSeletivo ProcessoComModalidadeAcEColeta()
    {
        ProcessoSeletivo processo = ProcessoComCorRacaColetada();
        processo.DefinirDistribuicaoVagas([DistribuicaoComModalidades(ModalidadeAmplaDoPsr())], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();

        return processo;
    }

    /// <summary>Processo em rascunho que oferta a modalidade ampla e uma cota da lei, e coleta COR_RACA.</summary>
    internal static ProcessoSeletivo ProcessoComCotaDaLeiOfertada()
    {
        ProcessoSeletivo processo = ProcessoComCorRacaColetada();
        ModalidadeSelecionada ampla = ModalidadeDe("AC", NaturezaLegalModalidade.Ampla);
        ModalidadeSelecionada cota = ModalidadeDe("LI_EP", NaturezaLegalModalidade.CotaReservada);
        processo.DefinirDistribuicaoVagas([DistribuicaoComModalidades(ampla, cota)], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();

        return processo;
    }

    private static ProcessoSeletivo ProcessoComCorRacaColetada()
    {
        ProcessoSeletivo processo = ProcessoBase();
        processo.DefinirItens([DadoColetadoDeTeste.Coletando("COR_RACA", 0).ComRotulo("Cor ou raça").DoTipo(TipoDeCampo.EscolhaUnica).Construir()])
            .IsSuccess.Should().BeTrue();

        return processo;
    }

    private static ConfiguracaoDistribuicaoVagas DistribuicaoComModalidades(params ModalidadeSelecionada[] modalidades)
    {
        ReferenciaRegra regraDistribuicao = RegrasDoCatalogoDeTeste.DistribuicaoInstitucional.Referencia();

        return ConfiguracaoDistribuicaoVagas.Criar(
            Guid.CreateVersion7(),
            new DistribuicaoDeVagasDeclarada { VagasOfertadasBase = 40, PercentualDaReservaLegal = 1m, RegraDeDistribuicao = regraDistribuicao, Modalidades = modalidades },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;
    }

    private static ModalidadeSelecionada ModalidadeAmplaDoPsr() => ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { Descricao = "Ampla concorrência", RegraRemanejamento = null, BaseLegal = "Res. Unifesspa 532/2021" }, 40).Value!;

    /// <summary>Dado derivado por regra, ativo, de escopo de inscrição, com a proteção de dados padrão dos testes.</summary>
    internal static DadoCandidatoView DadoDerivadoDoCatalogo(
        string codigo,
        string nome,
        TipoDoDado dominio,
        QuantidadeDeValores cardinalidade,
        string[]? valoresDominio,
        IReadOnlyList<DadoValorDominioViewItem> valoresDeclarados,
        FonteValoresDado? fonteValores) => new(
        Guid.CreateVersion7(), codigo, nome, "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(dominio), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(cardinalidade), valoresDominio, "INSCRICAO",
        $"REGRA_DE_CALCULO:{codigo}", valoresDeclarados, (fonteValores is { } fonteValoresInformada ? CodigoComRotulo<FonteValoresDado>.De(fonteValoresInformada) : null), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")),
        HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
        { Dependencias = [] };

    internal static ModalidadeSelecionada ModalidadeDe(string codigo, NaturezaLegalModalidade natureza) =>
        ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(codigo, natureza, natureza == NaturezaLegalModalidade.Ampla ? ComposicaoVagasModalidade.RestanteDasVagasOfertadas : ComposicaoVagasModalidade.SuplementarAoTotal) with { RegraRemanejamento = natureza == NaturezaLegalModalidade.CotaReservada ? RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento : null, BaseLegal = "base legal" }, 20).Value!;

    internal static CondicaoPrecondicaoInput Condicao(string dado, string operador, object valor) =>
        new(dado, operador, JsonSerializer.SerializeToElement(valor));

    internal static ConfiguracaoDerivacaoInput ConfigDerivado(params RegraDerivacaoInput[] regras) =>
        new(Derivado, regras);
}
