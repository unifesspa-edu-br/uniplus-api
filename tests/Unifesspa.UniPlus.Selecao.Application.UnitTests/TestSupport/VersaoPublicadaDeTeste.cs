namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Dá ao processo uma versão publicada cujo envelope congelou a classificação dos tipos de ato dados,
/// sem montar o codec real.
/// </summary>
internal static class VersaoPublicadaDeTeste
{
    public static void Publicar(
        ProcessoSeletivo processo,
        IProcessoSeletivoRepository repositorio,
        IRegistroCodecsEnvelope codecs,
        params TipoDeAtoCongelado[] congelados) =>
        Publicar(processo, processo, repositorio, codecs, congelados);

    /// <summary>
    /// Como <see cref="Publicar(ProcessoSeletivo, IProcessoSeletivoRepository, IRegistroCodecsEnvelope, TipoDeAtoCongelado[])"/>,
    /// mas com a configuração vinda de outra instância: a etapa é editada no lugar, e a configuração publicada tem de
    /// sobreviver à edição do agregado vivo.
    /// </summary>
    public static void Publicar(
        ProcessoSeletivo processo,
        ProcessoSeletivo processoDeOrigem,
        IProcessoSeletivoRepository repositorio,
        IRegistroCodecsEnvelope codecs,
        params TipoDeAtoCongelado[] congelados) =>
        Publicar(processo, processoDeOrigem, [.. processoDeOrigem.Etapas], repositorio, codecs, congelados);

    /// <summary>
    /// Como a anterior, mas com as etapas publicadas dadas: instâncias à parte, com a identidade das etapas vivas, como o
    /// codec as repõe do envelope.
    /// </summary>
    public static void Publicar(
        ProcessoSeletivo processo,
        ProcessoSeletivo processoDeOrigem,
        IReadOnlyList<EtapaProcesso> etapasPublicadas,
        IProcessoSeletivoRepository repositorio,
        IRegistroCodecsEnvelope codecs,
        params TipoDeAtoCongelado[] congelados)
    {
        VersaoConfiguracao versao = Abrir(processo, repositorio);
        codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(new EnvelopeReidratado(
            ConfiguracaoDoProcesso(processoDeOrigem, etapasPublicadas),
            DadosEdital.Criar("001/2027", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(30), Guid.CreateVersion7()).Value!,
            new string('a', 64), "America/Sao_Paulo", retificacao: null, conformidade: null, new DadosDeCatalogoDaConfiguracaoPublicada(TiposDeAtoCongelados: congelados.ToDictionary(static c => c.Codigo, StringComparer.Ordinal)))));
    }

    private static ConfiguracaoPublicada ConfiguracaoDoProcesso(ProcessoSeletivo processoDeOrigem, IReadOnlyList<EtapaProcesso> etapas) => new(
            new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, [.. processoDeOrigem.CronogramaFases]),
            new AvaliacaoDeclarada([.. etapas], [.. processoDeOrigem.CriteriosDesempate], ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
            {
                RegraCalculo = RegrasDoCatalogoDeTeste.ClassificacaoImportada.Referencia(),
                RegraOrdemAlocacao = RegrasDoCatalogoDeTeste.PrimeiraOpcaoPrioritaria.Referencia(),
            }).Value!),
            new VagasDeclaradas([.. processoDeOrigem.DistribuicaoVagas], new(1, false), processoDeOrigem.Fada is not null,
                processoDeOrigem.Fada, null, AtendimentoEspecializado.Criar([], [], []).Value!, null),
            new ExigenciasDeclaradas([.. processoDeOrigem.DocumentosExigidos], []),
            new ColetaDeclarada([], [], [], [],
                [], [], null),
            new DivulgacaoETaxaDeclaradas(null, null), null);

    /// <summary>A versão publicada que o codec não consegue ler.</summary>
    public static void PublicarIlegivel(
        ProcessoSeletivo processo,
        IProcessoSeletivoRepository repositorio,
        IRegistroCodecsEnvelope codecs,
        DomainError falhaDoCodec)
    {
        VersaoConfiguracao versao = Abrir(processo, repositorio);
        codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Failure(falhaDoCodec));
    }

    private static VersaoConfiguracao Abrir(ProcessoSeletivo processo, IProcessoSeletivoRepository repositorio)
    {
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(
            processo.Id, new DocumentoCongelado([1], "0.0.57", "canonical-json/sha256@v1", new string('a', 64)),
            Guid.CreateVersion7(), "sub", DateTimeOffset.UnixEpoch);
        repositorio.ObterVersaoAtualAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(versao);
        return versao;
    }
}
