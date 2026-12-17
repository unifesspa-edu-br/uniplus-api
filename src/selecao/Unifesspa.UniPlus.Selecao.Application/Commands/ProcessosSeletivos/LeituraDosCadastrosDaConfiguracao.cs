namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.MotivosDeDecisao;
using Domain.ProcessosSeletivos.Assinantes;
using Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Domain.ValueObjects;

using Microsoft.Extensions.Options;

using Services;

/// <summary>
/// O que a conferência da configuração lê dos cadastros vivos, uma vez e como valor, no mesmo instante da operação: os tipos
/// de ato únicos, o calendário vigente, os corretores das regras de consolidação, os motivos escolhidos com a situação de
/// cada um no cadastro e a precedência entre fases, esta só quando o cronograma mudou desde a versão publicada. O catálogo e
/// a proteção já vêm lidos e recopiados.
/// </summary>
public sealed class LeituraDosCadastrosDaConfiguracao(
    ResolucaoDosTiposDeAtoUnicos tiposDeAto,
    LeituraDoContextoDeContagemDePrazos contextos,
    LeituraDasRegrasCitadasNaConfiguracao leituraDasRegras,
    LeituraDasPrecedenciasDosCadastros precedencias,
    IMotivoDeDecisaoDoProcessoRepository motivos,
    IOptions<ProvaPresencialOptions> options,
    LeituraDosAssinantesDaConfiguracao assinantes)
{
    // O tipo que a versão vigente já congelou mantém a classificação dela: mudar o catálogo depois não alcança o processo já
    // publicado, nem pela retificação. O catálogo e o calendário valem no dia em que a operação publica.
    internal async Task<CadastrosDaConfiguracao> LerAsync(
        ProcessoSeletivo processo,
        ReferenciasDaOperacao referencias,
        OrigemDoCongelamento origem,
        IReadOnlyDictionary<string, TipoDeAtoCongelado> jaCongelados,
        CatalogoERecopia vivo,
        CancellationToken cancellationToken)
    {
        TiposDeAtoUnicosPorObjeto tipos = referencias.TipoDoAto is { } tipo
            ? await tiposDeAto.ParaOperacaoAsync(processo, tipo, referencias.AtosDaLinhagem, referencias.Instante.Dia, jaCongelados, cancellationToken).ConfigureAwait(false)
            : await tiposDeAto.ParaChecklistAsync(processo, referencias.AtosDaLinhagem, referencias.Instante.Dia, jaCongelados, cancellationToken).ConfigureAwait(false);
        ContextoDeContagemDePrazos contexto = await contextos.LerAsync(cancellationToken).ConfigureAwait(false);
        RegrasCitadasNaConfiguracao regrasCitadas = await leituraDasRegras.LerAsync(processo, cancellationToken).ConfigureAwait(false);
        MotivosEscolhidos escolhidos = await origem.EscolhaDeMotivosAsync(motivos, processo.Id, cancellationToken).ConfigureAwait(false);

        PrecedenciasDosCadastros lidas = await precedencias
            .LerAsync(origem.FasesDaVersaoPublicada(), processo.CronogramaFases, cancellationToken)
            .ConfigureAwait(false);

        CadastroDosAssinantes cadastro = await assinantes.LerAsync(origem.FasesDaVersaoPublicada(), processo.CronogramaFases, cancellationToken).ConfigureAwait(false);
        return Montar(contexto, vivo, tipos, regrasCitadas, escolhidos, lidas, cadastro);
    }

    private CadastrosDaConfiguracao Montar(ContextoDeContagemDePrazos contexto, CatalogoERecopia vivo,
        TiposDeAtoUnicosPorObjeto tipos, RegrasCitadasNaConfiguracao regras, MotivosEscolhidos escolhidos, PrecedenciasDosCadastros precedencias, CadastroDosAssinantes assinantes) =>
        new(contexto, vivo.Catalogo.DadosDeModalidade, tipos, regras.Corretores, vivo.Recopiado.Protecao.Exigencias,
            escolhidos, HistoricoDasVersoesPublicadas.Lido(vivo.Recopiado.Publicadas))
        {
            Regras = regras.Regras,
            NomesDasFases = vivo.Catalogo.NomesDasFases,
            MunicipiosDoGeo = vivo.MunicipiosDoGeo,
            LimiteDeMunicipiosDeProva = options.Value.LimiteDeMunicipios,
            Precedencias = precedencias,
            Assinantes = assinantes,
            CatalogoDosDados = CatalogoDosDadosCitadosDoVivo.De(vivo.Catalogo.Dados),
            DadosParaOpcoes = CatalogoDosDadosCitadosDoVivo.ParaOpcoes(vivo.Catalogo.Dados),
            DadosDoCandidato = CatalogoDosDadosCitadosDoVivo.DadosDoCandidato(vivo.Catalogo.Dados),
        };
}
