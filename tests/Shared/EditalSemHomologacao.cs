namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

/// <summary>Lê o edital publicado como ele fica depois da retificação que retira a homologação das inscrições.</summary>
internal sealed class EditalSemHomologacao(
    Func<ColetaDeclarada, ColetaDeclarada>? ajustarAColeta = null,
    Func<ExigenciasDeclaradas, ExigenciasDeclaradas>? ajustarAsExigencias = null) : IRegistroCodecsEnvelope
{
    private readonly EnvelopeCodec _leitor = new();

    public bool LeAVersao(string schemaVersion) => _leitor.LeAVersao(schemaVersion);

    public Result<EnvelopeReidratado> Reidratar(VersaoConfiguracao versao)
    {
        EnvelopeReidratado lido = _leitor.Reidratar(versao).Value!;
        ConfiguracaoPublicada publicada = lido.Configuracao;
        CronogramaDeclarado cronograma = new(
            publicada.Cronograma.Localidade, publicada.Cronograma.AlgoritmoContagemPrazo,
            [.. publicada.Cronograma.CronogramaFases.Where(static fase => fase.RegraDeHomologacao is null)], publicada.Cronograma.ConferenciasDasBancas);
        ConfiguracaoPublicada configuracao = new(
            cronograma, publicada.Avaliacao, publicada.Vagas, ajustarAsExigencias?.Invoke(publicada.Exigencias) ?? publicada.Exigencias,
            ajustarAColeta?.Invoke(publicada.Coleta) ?? publicada.Coleta, publicada.DivulgacaoETaxa, publicada.IdentificadorLegivel);

        return Result<EnvelopeReidratado>.Success(new(
            configuracao, lido.Dados, lido.HashDocumento, lido.FusoHorario, lido.Retificacao, lido.Conformidade, lido.DadosDeCatalogo));
    }
}
