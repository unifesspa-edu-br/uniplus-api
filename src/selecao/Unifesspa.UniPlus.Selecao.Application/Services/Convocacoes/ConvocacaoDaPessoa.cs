namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Abstractions;

using Domain.Entities;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Ingresso.Contracts;

/// <summary>Um formulário que a chamada pede e o prazo em que a pessoa convocada o envia.</summary>
public sealed record FormularioDaChamada(FormularioProcesso Formulario, JanelaDeTempo Prazo);

/// <summary>Uma convocação da pessoa, com a versão do edital fixada na chamada e os formulários que ela pede.</summary>
public sealed record ConvocacaoDaPessoa(
    ConvocacaoView Convocacao, EnvelopeReidratado Versao, IReadOnlyList<FormularioDaChamada> Formularios);

/// <summary>A inscrição de quem chama e as convocações dela no processo seletivo.</summary>
public sealed record ConvocacoesDaPessoa(Inscricao Inscricao, IReadOnlyList<ConvocacaoDaPessoa> Convocacoes);
