CREATE DATABASE orders_db;
CREATE DATABASE payments_db;

\connect orders_db
CREATE TABLE orders (
    id uuid PRIMARY KEY,
    user_id uuid NOT NULL,
    amount numeric(28,2) NOT NULL CHECK (amount > 0),
    description text NOT NULL CHECK (length(description) BETWEEN 1 AND 1000),
    status text NOT NULL CHECK (status IN ('NEW', 'FINISHED', 'CANCELLED'))
);
CREATE INDEX orders_user_idx ON orders(user_id);
CREATE TABLE outbox (
    id uuid PRIMARY KEY,
    subject text NOT NULL,
    payload jsonb NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    published_at timestamptz
);
CREATE INDEX pending_outbox_idx ON outbox(created_at) WHERE published_at IS NULL;

\connect payments_db
CREATE TABLE accounts (
    user_id uuid PRIMARY KEY,
    balance numeric(28,2) NOT NULL DEFAULT 0 CHECK (balance >= 0)
);
CREATE TABLE payments (
    order_id uuid PRIMARY KEY,
    user_id uuid NOT NULL,
    amount numeric(28,2) NOT NULL CHECK (amount > 0),
    success boolean NOT NULL
);
CREATE TABLE inbox (
    message_id uuid PRIMARY KEY,
    processed_at timestamptz NOT NULL DEFAULT now()
);
CREATE TABLE outbox (
    id uuid PRIMARY KEY,
    subject text NOT NULL,
    payload jsonb NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    published_at timestamptz
);
CREATE INDEX pending_outbox_idx ON outbox(created_at) WHERE published_at IS NULL;
