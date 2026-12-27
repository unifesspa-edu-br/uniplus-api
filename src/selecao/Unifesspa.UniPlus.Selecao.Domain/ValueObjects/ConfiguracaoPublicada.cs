namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>Os blocos da configuração reconstruídos a partir de uma versão congelada.</summary>
/// <remarks>
/// As entidades dos blocos são mutáveis; a comparação da configuração se faz pelo conteúdo congelado,
/// sem prometer igualdade de valor para as listas e as entidades que ela contém.
/// </remarks>
public sealed class ConfiguracaoPublicada
{
    public ConfiguracaoPublicada(
        CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao, VagasDeclaradas vagas,
        ExigenciasDeclaradas exigencias, ColetaDeclarada coleta, DivulgacaoETaxaDeclaradas divulgacaoETaxa,
        IdentificadorLegivel? identificadorLegivel)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(vagas);
        ArgumentNullException.ThrowIfNull(exigencias);
        ArgumentNullException.ThrowIfNull(coleta);
        ArgumentNullException.ThrowIfNull(divulgacaoETaxa);
        Cronograma = cronograma;
        Avaliacao = avaliacao;
        Vagas = vagas;
        Exigencias = exigencias;
        Coleta = coleta;
        DivulgacaoETaxa = divulgacaoETaxa;
        IdentificadorLegivel = identificadorLegivel;
    }

    /// <summary>O nome do processo na versão, que pode não ser o atual. Toda versão publicada o tem.</summary>
    public string? Nome { get; init; }

    /// <summary>A regra de abreviação do nome que a versão gravou; nula quando ela não publica o nome abreviado.</summary>
    public string? RegraDoNomeAbreviado { get; init; }

    public IReadOnlyList<ProcessosSeletivos.Dados.DatasDeReferenciaDosDados.DataDoDado> DatasDeReferenciaDosDados { get; init; } = [];

    /// <summary>O formulário dono de cada dado calculado no envio, escolhido na publicação.</summary>
    public IReadOnlyList<ProcessosSeletivos.Dados.FormulariosDonosDosDadosCalculados.DonoDoDado> DonosDosDadosCalculados { get; init; } = [];

    public CronogramaDeclarado Cronograma { get; }
    public AvaliacaoDeclarada Avaliacao { get; }
    public VagasDeclaradas Vagas { get; }
    public ExigenciasDeclaradas Exigencias { get; }
    public ColetaDeclarada Coleta { get; }
    public DivulgacaoETaxaDeclaradas DivulgacaoETaxa { get; }
    public IdentificadorLegivel? IdentificadorLegivel { get; }

    public string? TipoDeAtoDeReferenciaDaAnalise { get; init; }
    public DeclaracaoDaProvaPresencial? ProvaPresencial { get; init; }
    public DeclaracaoDaImportacaoDoResultado? ImportacaoDoResultado { get; init; }
    public CadastroDeReservaPorChamada CadastroDeReserva { get; init; } = CadastroDeReservaPorChamada.SemReserva;
    public ManifestacaoDeInteresse? ManifestacaoDeInteresse { get; init; }
    public IReadOnlyList<MotivoDeDecisaoDeclarado> MotivosDeDecisao { get; init; } = [];

    /// <summary>As derivações configuradas e as que a união das ofertas escolhidas define.</summary>
    public IReadOnlyList<ConfiguracaoDerivacaoDado> DerivacoesEfetivas(IReadOnlyCollection<Guid>? ofertasDeCurso = null) =>
        DerivacoesDaOferta.Efetivas(Coleta.RegrasDerivacao, DerivacoesDaOferta.DistribuicaoDasOfertas(Vagas.DistribuicaoVagas, ofertasDeCurso ?? []));
}
